"""Shared pytest configuration and repository path fixtures for Project Decoy V5.0."""

from __future__ import annotations

import os
import sys

TESTS_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.dirname(TESTS_DIR)
BACKEND_DIR = os.path.join(PROJECT_ROOT, "backend")
MODELS_DIR = os.path.join(BACKEND_DIR, "models")
DATASETS_DIR = os.path.join(PROJECT_ROOT, "datasets")
FIXTURES_DIR = os.path.join(TESTS_DIR, "fixtures")

if BACKEND_DIR not in sys.path:
    sys.path.insert(0, BACKEND_DIR)
