using System; namespace Quest3TriggerUI { internal static partial class PresetSweepGate {
        private static bool ShouldDeferInteractiveIdleGc(float now) {
            // The normal idle growth GC is elective. Do not defer a GC
            // under pressure or when we cannot establish heap headroom.
            try {
                long free, cap;
                if (MemoryHeadroom() &&
                    !HeapNearExhaustion(out free, out cap) &&
                    free >= 0L && cap > 0L) {
                    var sc = SuperController.singleton;
                    bool interactive = VaM.Memory.UiBridge.VrActivity ||
                        ((object)sc != null && sc.MainHUDVisible);
                    if (interactive) {
                        if (_idleInteractiveDeferAt <= 0f) {
                            _idleInteractiveDeferAt = now;
                            Log("defer normal idle GC for active HUD/VR input (8s maximum)");
                        }
                        if (now-_idleInteractiveDeferAt < 8f) return true;
                    }
                }
            } catch (Exception) {
                // Unknown telemetry: preserve original collection path.
            }
            _idleInteractiveDeferAt = 0f;
            return false;
        }
}}