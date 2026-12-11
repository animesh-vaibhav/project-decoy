# Future Research: Cooperative Multi-Agent Mesh Network (`MULTI_AGENT_SYSTEM.md`)

> [!NOTE]
> **Status: Planned / Research Concept (Not Implemented).**
> This document outlines a **simulated** multi-vehicle communication and coordination architecture, distinct from deployed physical subsea acoustic modems.

## 1. Description
Extend Project Decoy from a single 6-DOF vehicle (`AUVSimulationBackend`) to $N$ concurrent autonomous underwater decoys forming a cooperative acoustic/telemetry mesh for distributed area survey, formation keeping, and coordinated decoy behavior.

## 2. Potential Benefit
- Enables cooperative lawnmower survey partitioning, shared disturbance-field mapping, and resilience when one simulated node drops offline.

## 3. Required Components & Dependencies
- **Multi-Instance Backend Orchestrator:** Vectorized or multi-process `AUVSimulationBackend` array (`N = 2..8` vehicles) with unique vehicle IDs.
- **Simulated Acoustic Mesh Layer:** Range-limited (`c(T,S,z)`-dependent propagation delay), bandwidth-capped, packet-loss-modeled inter-agent message bus (distinguished clearly from ideal localhost UDP).
- **Distributed Task Allocator (`navigation/`):** Auction-based or Voronoi-partitioned waypoint assignment.
- **Unity Multi-Rig Visualizer:** Instanced `AUVVisualRig` pool + dynamic mesh link `LineRenderer` overlay showing packet latency and link health.

## 4. Technical Challenges, Scalability & Hardware Implications
- Running `N` independent `UKF` + `RK4` + `ONNX` loops on CPU scales linearly: at `~4.5 ms` per vehicle, `N = 6` vehicles reaches `~27 ms` (`54%` of `50 ms` `20 Hz` budget) on `Ryzen AI 7 350`. Scaling beyond `N = 8` requires multiprocessing or batched ONNX inference (`[N, 12]`).
- Unity rendering `N > 6` full cutaway rigs with `ParticleSystem` wakes requires LOD1 hull sharing to preserve `50+ FPS` on `Radeon 860M`.

## 5. Suggested Stages
1. **Stage 1:** Multi-vehicle backend instance manager + indexed UDP telemetry headers (`vehicle_id`).
2. **Stage 2:** Ideal-link leader-follower formation keeping + collision avoidance.
3. **Stage 3:** Simulated acoustic channel latency/dropout model + cooperative survey partitioning.
