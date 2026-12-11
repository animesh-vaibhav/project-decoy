# Future Interactive Environmental Obstacles (`INTERACTIVE_OBSTACLES.md`)

## Objective
Upgrade from analytical 2D circular seabed exclusion zones (`COASTAL_ROCKS`, `NORMAL_ROCKS`, `DEEP_ROCKS`) to physically meaningful 3D obstacles, interactable subsea artifacts (buoys, pipelines, hydrothermal vents, sunken structures), and simulated sensor occlusion.

## Proposed Architecture & Stages
1. **Stage 1 — Synchronized Obstacle Registry (`Communication` + `Navigation`):**
   - *Description:* Serialize Unity scene obstacle bounding volumes (capsules/boxes/meshes) at scene load over UDP/JSON to Python `NavigationPlanner`.
   - *Dependencies:* `SimulationSessionManager.cs`, `udp_bridge.py`, `guidance_planner.py`.
   - *Complexity:* Low–Medium.
2. **Stage 2 — Simulated Forward-Looking Sonar (FLS) & Raycast Occlusion (`Sensors`):**
   - *Description:* Compute synthetic range-bearing returns (`Physics.Raycast` batch in Unity or spatial octree in Python) to detect unknown obstacles dynamically without pre-shared maps.
   - *Technical Challenges:* Raycast budget on CPU/GPU; handling acoustic shadow zones behind rocks.
   - *Complexity:* Medium.
3. **Stage 3 — 3D APF / RRT* Local Re-Planning (`Navigation`):**
   - *Description:* Replace static 2D segment detours with 3D local receding-horizon path planning over dynamic obstacle costmaps.
   - *Hardware Implications:* Keep planner grid coarse (`0.5 m` cells) so Python step remains `< 15 ms` within the `50 ms` `20 Hz` budget.
   - *Complexity:* High (Research required).
4. **Stage 4 — Interactable Inspection Targets (`Frontend` + `Physics`):**
   - *Description:* Add inspectable acoustic beacons/valves that emit ping signatures and register proximity inspection completion.
   - *Complexity:* Medium.
