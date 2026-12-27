using System;
namespace VaM.Memory {
    // Build-only stand-in. Merger maps call to existing exact cold service.
    internal static class UiBridge { internal static bool VrActivity { get { return false; } } }
}
namespace Quest3TriggerUI {
    internal static class PresetSweepGate {
        private static float _idleInteractiveDeferAt;
        private static bool MemoryHeadroom() { return false; }
        private static bool HeapNearExhaustion(out long free, out long cap) { free=cap=-1;return false; }
        private static void Log(string message) {}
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
    }
}
