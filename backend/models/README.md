# Backend Models (`backend/models/`)

This directory contains the two primary dynamical models powering Project Decoy V5.0, each with its own dedicated documentation, parameter reference, implementation pointer, and reproducible validation pipeline:

| Directory | Role | Active Artifact / Source of Truth |
| :--- | :--- | :--- |
| [fossen/](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/models/fossen/ABOUT.md) | Analytical 6-DOF hydrodynamic rigid-body & propulsion model | [decoy_backend/physics/](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/decoy_backend/physics/fossen_dynamics.py) |
| [pinn_onnx/](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/models/pinn_onnx/ABOUT.md) | Conditioned Physics-Informed Neural Network + NNDO exported to ONNX | [sota_pinn_nndo_v2.onnx](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/models/pinn_onnx/sota_pinn_nndo_v2.onnx) |

## How Fossen and PINN Interact at Runtime

1. **In `fossen` mode (`--controller fossen`):** The backend computes the analytical reference wrench $\boldsymbol{\tau}_{\text{fossen}} = \mathbf{M}(\rho)\dot{\boldsymbol{\nu}}_{\text{ref}} + \mathbf{C}(\boldsymbol{\nu})\boldsymbol{\nu} + \mathbf{D}(\boldsymbol{\nu}, \rho, \mu)\boldsymbol{\nu} + \mathbf{g}(\boldsymbol{\eta})$ directly from the Fossen equations.
2. **In `pinn` mode (`--controller pinn`):** `PinnOnnxRuntime` runs `sota_pinn_nndo_v2.onnx`, checks finiteness and positive-definiteness of $\mathbf{M}_{\text{dyn}}$, isolates the learned residual relative to the diagonal training surrogate (`tau_diag_ref`) so analytical aft-fin weathervaning (`95 * u_fwd * v`) is preserved, applies the $\pm 35^\circ$ OOD pitch gate, and blends the filtered bounded residual onto $\boldsymbol{\tau}_{\text{fossen}}$.
