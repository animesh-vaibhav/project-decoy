"""Simulation backend orchestrator and offline dataset synthesis."""

from .backend import AUVSimulationBackend
from .dataset_generator import DATASET_COLUMNS, generate_sota_dataset

__all__ = ["AUVSimulationBackend", "DATASET_COLUMNS", "generate_sota_dataset"]
