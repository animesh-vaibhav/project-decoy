# Project Decoy Datasets (`datasets/`)

All physics training and evaluation datasets for Project Decoy are stored here with strict separation between unmodified raw artifacts and derived splits or statistics:

- **`raw/`**: Original, immutable dataset files (`sota_auv_dataset.h5`, `sota_auv_dataset.csv`, `sota_auv_dataset_100k_v1.csv`). Never overwrite files in `raw/` during preprocessing.
- **`processed/`**: Derived summary statistics, evaluation slices, or normalized manifests generated reproducibly from `raw/`.
- **`manifests/`**: Machine-readable provenance and SHA-256 integrity manifests ([sota_auv_dataset_manifest.json](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/datasets/manifests/sota_auv_dataset_manifest.json)).

## Provenance Summary
Every dataset in this repository is **synthetically generated in-house** using the Project Decoy 6-DOF Fossen RK4 simulator ([dataset_generator.py](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/backend/decoy_backend/simulation/dataset_generator.py), originally `sota_auv_generator.py`). No external third-party dataset download is used.

See [DATASET_CATALOG.md](file:///C:/Users/KIIT/Desktop/ML%20JUPYTER/project%20decoy/datasets/DATASET_CATALOG.md) for the complete 56-column schema, units, split policy, and checksums.
