using System;
using System.Collections.Generic;
using UnityEngine;

namespace Quest3TriggerUI
{
    // Appearance data only. No GameObjects, material setters or live morph writes here.
    internal sealed class PresetMorphSplit
    {
        internal readonly Dictionary<int, Vector3> Vertices = new Dictionary<int, Vector3>();
        internal readonly Dictionary<string, DAZMorphFormula> Bones = new Dictionary<string, DAZMorphFormula>();
        internal bool HasData
        {
            get
            {
                foreach (Vector3 d in Vertices.Values) if (d.x != 0f || d.y != 0f || d.z != 0f) return true;
                foreach (DAZMorphFormula f in Bones.Values) if (f.multiplier != 0f) return true;
                return false;
            }
        }

        // Adapted from ceq3 MorphMergeAndSplit.2 (CC BY), ExportMorphs/Auto fix head height.
        // Its 12 shoulder samples separate body height from intrinsic head shape.
        // Translation is moved, not discarded: face + body still equals the full input.
        internal static void BalanceHeight(PresetMorphSplit face, PresetMorphSplit body)
        {
            float mean = 0f;
            foreach (string v in "13522,187,186,11185,11113,11139,211,11114,185,257,2710,11115".Split(','))
            {
                Vector3 d;
                if (face.Vertices.TryGetValue(int.Parse(v), out d)) mean += d.y;
            }
            mean /= 12f;
            if (mean == 0f) return;
            for (int v = 0; v < 21556; v++) if (PresetMorphHeadMask.Contains(v))
            {
                face.OffsetVertex(v, -mean);
                body.OffsetVertex(v, mean);
            }
            foreach (string bone in "neck,head,rEye,lEye,upperJaw,lowerJaw,tongueBase,tongue01,tongue02,tongue03,tongue04,tongue05,tongueTip".Split(','))
            {
                face.OffsetBone(bone, -mean);
                body.OffsetBone(bone, mean);
            }
        }

        private void OffsetVertex(int vertex, float y)
        {
            Vector3 d; Vertices.TryGetValue(vertex, out d);
            d.y += y; Vertices[vertex] = d;
        }

        private void OffsetBone(string bone, float y)
        {
            string key = ((int)DAZMorphFormulaTargetType.BoneCenterY).ToString() + ":" + bone;
            DAZMorphFormula f;
            if (Bones.TryGetValue(key, out f)) y += f.multiplier;
            Bones[key] = new DAZMorphFormula { target = bone, targetType = DAZMorphFormulaTargetType.BoneCenterY, multiplier = y };
        }

        private static readonly HashSet<string> HeadBones = new HashSet<string>(
            "neck,head,rEye,lEye,upperJaw,lowerJaw,tongueBase,tongue01,tongue02,tongue03,tongue04,tongue05,tongueTip".Split(','));
        internal static bool HeadBone(string name) { return HeadBones.Contains(name); }

        internal void Add(DAZMorph morph, float scale, bool mainBank, bool face,
            Func<string, DAZMorph> resolve, HashSet<DAZMorph> stack)
        {
            if (!stack.Add(morph)) throw new InvalidOperationException("变形联动循环: " + morph.uid);
            try
            {
                // Independent pose controls are excluded by Apply. A pose
                // morph driven by an appearance morph (e.g. Brow Outer Up)
                // contributes to that appearance and must be baked with it.
                if (morph.hasMCMFormulas)
                    throw new InvalidOperationException("外观变形关联了动态校正: " + morph.uid);
                if (!morph.deltasLoaded) morph.LoadDeltas();
                if (morph.numDeltas > 0 && (morph.deltas == null || morph.deltas.Length != morph.numDeltas))
                    throw new InvalidOperationException("变形顶点数据缺失: " + morph.uid);
                if (morph.deltas != null) foreach (DAZMorphVertex d in morph.deltas)
                {
                    if (d.vertex < 0)
                        throw new InvalidOperationException("变形顶点超出当前网格: " + morph.uid);
                    // Merger exports can contain UV/extra vertices beyond the
                    // base head mask. Preserve them in body, as MorphMAS does;
                    // native morph application bounds-checks its vertex buffer.
                    bool head = mainBank && PresetMorphHeadMask.Contains(d.vertex);
                    if (head != face) continue;
                    Vector3 old;
                    Vertices.TryGetValue(d.vertex, out old);
                    Vector3 value = old + d.delta * scale;
                    Finite(value.x); Finite(value.y); Finite(value.z);
                    Vertices[d.vertex] = value;
                }
                if (morph.formulas != null) foreach (DAZMorphFormula f in morph.formulas)
                {
                    Finite(f.multiplier);
                    if (f.targetType == DAZMorphFormulaTargetType.MCM || f.targetType == DAZMorphFormulaTargetType.MCMMult)
                        throw new InvalidOperationException("外观变形关联了动态校正: " + morph.uid);
                    if (f.targetType == DAZMorphFormulaTargetType.MorphValue)
                    {
                        DAZMorph child = resolve(f.target);
                        // Match native MorphValue evaluation: absent targets
                        // contribute nothing; retain the morph's own deltas.
                        if (child == null) continue;
                        Add(child, scale * f.multiplier, mainBank, face, resolve, stack);
                        continue;
                    }
                    // Overall scale belongs to body. Head-local proportions use head bones.
                    bool head = mainBank && f.targetType != DAZMorphFormulaTargetType.GeneralScale && HeadBone(f.target);
                    if (head != face) continue;
                    string key = ((int)f.targetType).ToString() + ":" + f.target;
                    DAZMorphFormula old;
                    float value = f.multiplier * scale;
                    if (Bones.TryGetValue(key, out old)) value += old.multiplier;
                    Finite(value);
                    Bones[key] = new DAZMorphFormula { targetType = f.targetType, target = f.target, multiplier = value };
                }
            }
            finally { stack.Remove(morph); }
        }

        internal DAZMorph MakeMorph()
        {
            int[] vertices = new int[Vertices.Count]; Vertices.Keys.CopyTo(vertices, 0); Array.Sort(vertices);
            List<DAZMorphVertex> deltas = new List<DAZMorphVertex>();
            foreach (int vertex in vertices)
            {
                Vector3 d = Vertices[vertex];
                if (d.x != 0f || d.y != 0f || d.z != 0f)
                    deltas.Add(new DAZMorphVertex { vertex = vertex, delta = d });
            }
            string[] keys = new string[Bones.Count]; Bones.Keys.CopyTo(keys, 0); Array.Sort(keys, StringComparer.Ordinal);
            List<DAZMorphFormula> formulas = new List<DAZMorphFormula>();
            foreach (string key in keys) if (Bones[key].multiplier != 0f) formulas.Add(Bones[key]);
            return new DAZMorph { deltas = deltas.ToArray(), numDeltas = deltas.Count,
                formulas = formulas.ToArray(), deltasLoaded = true,
                min = -10f, max = 10f, visible = true, isRuntime = true,
                region = "Quest3 变形收藏", group = "Quest3 变形收藏" };
        }

        internal static void Finite(float value)
        { if (float.IsNaN(value) || float.IsInfinity(value)) throw new InvalidOperationException("变形包含非有限数值"); }
    }
}
