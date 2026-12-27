# VaM.Memory 1.8.26 bounded idle GC overlay

Only the exact VaM-Load-Acceleration 1.8.26-r5 official archive and its exact Memory payload base are accepted.
The suite keeps the original official archive intact, validates both overlay hashes, stages the candidate and updates the upstream payload manifest before invoking the existing transactional installer.

This changes only the idle-GC scheduling path (+ helper), preserving 2,411 other methods and original assembly references, identity and resources.
Isolated policy checks passed an eight-second bounded defer window, recent UI interaction, VR, allocation/physical/heap pressure and unknown telemetry.
Actual gameplay performance and headset interaction must be validated separately; no guaranteed FPS or latency improvement is claimed.
The local Memory 1.8.33 build is intentionally not redistributed as this public 1.8.26 dependency.

Source: IdleGcPolicyDonor.cs, MergeIdleGc.cs, VerifyMemoryDiff.cs, policy tests. Exact SHA-256 lock in ../../dependencies.lock.json.
