# Third-party parts

| Part | Where | Made by | Licence |
|---|---|---|---|
| YOLOv8n person detection model, trained on COCO | `Tools/yolo-640.onnx` (as downloaded), `Assets/Resources/Models/yolo.onnx` (changed) | Ultralytics; ONNX file from Unity's [inference-engine-yolo](https://huggingface.co/unity/inference-engine-yolo) page | AGPL-3.0 ([Ultralytics](https://www.ultralytics.com/license)); the Unity page is marked GPL-3.0 |
| Oswald font | `Assets/Resources/Fonts/Display.ttf` | The Oswald Project Authors | SIL Open Font License 1.1, text next to the font |
| Inter font | `Assets/Resources/Fonts/Body.ttf` | The Inter Project Authors | SIL Open Font License 1.1, text next to the font |

**Change to the model (December 2026):** `Tools/resize_model.py` changed its input from 640 × 640 to 512 × 288. The trained weights are the same.

**Not in this repository:** the Unity engine and the Unity packages listed in `Packages/manifest.json`. Unity downloads them when you open the project, and they have their own licences from Unity.
