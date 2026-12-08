# V3.9 Next Steps & Future Roadmap

1. **Dedicated 3D Vertical Tunnel Duct Geometry**: Add explicit flush hull vertical tunnel thruster cowlings & micro-bubble emitters in `AUVVisualRig` tied directly to port `5007` `vertFanRpms[0..3]` for visual fan spin symmetry with the 4 horizontal fans.
2. **Dynamic Obstacle / Bathymetry Raycast Grid**: Connect Unity Terrain/Seabed height sampling cleanly to dynamic seabed depth updates over uneven bathymetric ridges instead of scalar scene depth planes.
3. **Hardware-in-the-Loop (HIL) Joystick Profiles**: Persist user-preferred deadzone/sensitivity curves across HUD sliders, Xbox/DualSense gamepads, and on-screen dual virtual joysticks.
4. **Release Tagging**: After manual interactive smoke test on the user's target hardware, tag `v3.9-dynamics-stability` cleanly and merge to `main` when ready to publish.
