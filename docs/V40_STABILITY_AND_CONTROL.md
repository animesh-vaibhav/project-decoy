# V4.0 Stability and Control Architecture

**Files**: [sota_interactive_backend.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_interactive_backend.py), [sota_auv_generator.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/sota_auv_generator.py)

---

## 1. Cascaded Control Structure
```
Guidance / Mission State (IDLE / PATH_FOLLOWING / APPROACH / CAPTURE / HOLD / RECOVERY)
        |
        v
Braking & ILOS Reference Shaping (v_cap = sqrt(2 * 0.50 * max(dist - 0.30, 0)))
        |
        v
Position, Attitude & Body-Velocity Control + NDO (tau_d_hat) + Bounded PINN Residual
        |
        v
Actuator Allocator (8-Fan Priority Clipping + Flow-Blended X-Fins + 140 deg/s Slew)
        |
        v
Fossen 6-DOF RK4 Plant (20 Hz) -> UKF State Estimation -> UDP 5006 Telemetry
```

## 2. Key V4.0 Stability Improvements
1. **Braking Envelope & Setpoint Rate Shaping**: Replaced unconstrained proportional steps with physics-grounded stopping distance velocity cap (`sqrt(2 * 0.50 * max(dist - 0.30, 0))`) and ramped manual/velocity setpoints (`_vel_sp_ramped`, `_manual_ramped`), preventing high-speed arrivals from flipping pitch/yaw.
2. **Low-Flow X-Fin Blend**: At stationary/low water speed (`v_rel < 0.60 m/s`), `fin_flow_authority = clip((v_rel_mag - 0.15) / 0.45, 0.0, 1.0)` prevents `tau_des / fin_k` gain blowup from amplifying UKF noise into `+/-25°` slamming.
3. **Fin Servo Rate Limit**: Enforced `140 deg/s` slew limit (`±7 deg/step` at `dt = 0.05 s`) matching physical marine fin actuator speed.
4. **NDO Disturbance Estimation vs No-NDO Baseline**: Under `14,-8,45` hover with cross-current (`benchmark_ml_v40.py`), `Fossen + NDO` reduces steady error from `4.43 m` (`max|rpy| = 112.5°`) down to `0.19 m` (`max|rpy| = 0.1°`).
5. **High-Surge (+/-1.0) & Sway Decoupling**: Both forward and reverse full manual surge remain `< 2°` roll/yaw (`max_u > 1.8 m/s`); pure `+1.2 m/s` sway holds Earth depth within `< 0.15 m`.
