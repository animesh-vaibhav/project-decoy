# V4.0 Next Steps (Optional Future Enhancements)

1. **Future PINN Retraining (Non-Blocking)**: If retraining `sota_pinn_nndo_v2.onnx` in a future ML cycle (`train_conditioned_pinn.py`), include the aft tail weathervane damping matrix term and fin flow-loss curve directly in the supervisor dataset so raw PINN predictions require smaller residual bounds.
2. **Acoustic & Sonar Raycast Expansion**: Optional future GPU-free bathymetry multi-ping visualization inside the existing `SONAR` scope painter.
3. **Final Build Packaging**: When ready for standalone distribution after final review, export a Windows Player build (`1280 × 720` default, Low quality tier) bundled with a one-click backend launcher.
