/*
MIT License

Copyright (c) 2019 ProjectCanyon

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
*/

// Genesis 2 head mask from MorphMerger 1.0.7b. Inclusive ranges are lossless.
namespace Quest3TriggerUI
{
    internal static class PresetMorphHeadMask
    {
        private static readonly bool[] Head = Build();
        private static bool[] Build()
        {
            bool[] mask = new bool[21556];
            string ranges = "61-61,85-85,184-191,210-211,256-260,263-264,1257-1265,1317-2054,2064-2076,2079-2087,2090-2090,2103-2116,2121-2129,2133-2269,2274-2295,2441-2441,2472-2536,2608-2612,2616-2625,2702-2747,2784-2784,3055-3062,3067-3135,3137-3355,4211-5813,5871-5894,5966-6073,6167-6272,7256-7774,8255-8465,8858-8860,8887-8889,9006-9295,9787-10002,10004-10008,10372-10372,10376-10376,10381-10385,10499-10517,10524-10524,10530-10538,10790-10799,10896-10927,10989-10989,11013-11013,11112-11119,11138-11139,11184-11188,11191-11192,12185-12193,12245-13101,13105-13126,13270-13270,13298-13358,13423-13427,13431-13438,13515-13557,13848-13853,13858-14132,14987-16538,16595-16616,16688-16795,16887-16982,17961-18454,18926-19136,19529-19531,19555-19556,19672-19961,20453-20661,20663-20667,21031-21031,21034-21034,21039-21043,21154-21172,21179-21179,21185-21193,21441-21450,21531-21555";
            foreach (string range in ranges.Split(','))
            {
                string[] ends = range.Split('-');
                for (int i = int.Parse(ends[0]); i <= int.Parse(ends[1]); i++) mask[i] = true;
            }
            return mask;
        }
        internal static bool Contains(int vertex)
        { return vertex >= 0 && vertex < Head.Length && Head[vertex]; }
    }
}
