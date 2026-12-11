# Fossen 6-DOF Implementation Reference

The single active source of truth for the Fossen 6-DOF marine vehicle model lives in `backend/decoy_backend/physics/` and `backend/decoy_backend/configuration/`:

- **Constants & Vehicle Geometry:** [parameters.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/decoy_backend/configuration/parameters.py)
- **Quaternions, SO(3), and Seawater CTD Equations:** [math_utils.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/decoy_backend/physics/math_utils.py)
- **6-DOF Mass, Coriolis, Damping, Restoring, Waves & RK4:** [fossen_dynamics.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/decoy_backend/physics/fossen_dynamics.py)
- **9-Unit Propulsion Geometry & Actuator Allocation:** [propulsion.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/decoy_backend/physics/propulsion.py)

No duplicate copy of the implementation is maintained inside this folder; see [ABOUT.md](../ABOUT.md) and [PARAMETERS.md](../PARAMETERS.md) for full mathematical documentation.
