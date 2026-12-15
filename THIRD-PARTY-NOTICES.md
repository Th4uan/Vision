# Komponenty zewnętrzne

Vision korzysta z poniższych bibliotek i modeli. Każdy z nich podlega własnej licencji; pełne treści licencji znajdują się w repozytoriach źródłowych podanych niżej.

## Dołączane do aplikacji Windows

| Komponent | Zastosowanie | Licencja | Źródło |
|---|---|---|---|
| Softcam | kamera wirtualna (filtr DirectShow) | MIT | https://github.com/tshino/softcam |
| Robust Video Matting (model `rvm_mobilenetv3_fp32.onnx`) | wycinanie osoby z tła | GPL-3.0 | https://github.com/PeterL1n/RobustVideoMatting |
| YuNet (model `face_detection_yunet_2023mar.onnx`, OpenCV Zoo) | wykrywanie twarzy i oczu (styl teleportu Rinnegan) | MIT | https://github.com/opencv/opencv_zoo/tree/main/models/face_detection_yunet |
| MediaPipe Hands ONNX (`palm_detection_full_inf_post_192x192.onnx`, `hand_landmark_sparse_Nx3x224x224.onnx`) | rozpoznawanie gestów dłoni | Apache-2.0 | https://github.com/PINTO0309/hand-gesture-recognition-using-onnx |
| ONNX Runtime (DirectML) | uruchamianie modeli AI | MIT | https://github.com/microsoft/onnxruntime |
| OpenCvSharp | obróbka obrazu i wideo | Apache-2.0 | https://github.com/shimat/opencvsharp |
| OpenCV | obróbka obrazu i wideo (biblioteka natywna) | Apache-2.0 | https://github.com/opencv/opencv |
| CommunityToolkit.Mvvm | MVVM | MIT | https://github.com/CommunityToolkit/dotnet |

## Dołączane do aplikacji Linux

| Komponent | Zastosowanie | Licencja | Źródło |
|---|---|---|---|
| Avalonia UI | interfejs aplikacji (X11/Wayland przez XWayland) | MIT | https://github.com/AvaloniaUI/Avalonia |
| Inter (Avalonia.Fonts.Inter) | czcionka interfejsu | OFL-1.1 | https://github.com/rsms/inter |
| Material Design Icons | wektorowe ikony (ścieżki SVG) | Apache-2.0 / Pictogrammers Free License | https://github.com/Templarian/MaterialDesign-SVG |
| Robust Video Matting (model `rvm_mobilenetv3_fp32.onnx`) | wycinanie osoby z tła | GPL-3.0 | https://github.com/PeterL1n/RobustVideoMatting |
| YuNet (model `face_detection_yunet_2023mar.onnx`, OpenCV Zoo) | wykrywanie twarzy i oczu (styl teleportu Rinnegan) | MIT | https://github.com/opencv/opencv_zoo/tree/main/models/face_detection_yunet |
| ONNX Runtime (CPU / opcjonalnie CUDA) | uruchamianie modeli AI | MIT | https://github.com/microsoft/onnxruntime |
| OpenCvSharp | obróbka obrazu i wideo | Apache-2.0 | https://github.com/shimat/opencvsharp |
| OpenCV (runtime linux-x64) | obróbka obrazu i wideo (biblioteka natywna) | Apache-2.0 | https://github.com/opencv/opencv |
| CommunityToolkit.Mvvm | MVVM | MIT | https://github.com/CommunityToolkit/dotnet |

`v4l2loopback` jest zewnętrznym modułem jądra Linux instalowanym przez użytkownika (GPL-2.0, https://github.com/umlaeute/v4l2loopback) i nie jest dołączony do repozytorium.

## Dołączane do aplikacji Android

| Komponent | Zastosowanie | Licencja | Źródło |
|---|---|---|---|
| .NET MAUI | interfejs aplikacji | MIT | https://github.com/dotnet/maui |
| AndroidX CameraX (powiązania .NET) | obsługa aparatu | Apache-2.0 / MIT | https://github.com/dotnet/android-libraries |
| CommunityToolkit.Mvvm | MVVM | MIT | https://github.com/CommunityToolkit/dotnet |

## Uwagi

- Softcam zawiera bibliotekę DirectShow Base Classes z Microsoft Windows Samples (licencja MIT).
- Model Robust Video Matting jest udostępniany na licencji GPL-3.0; z tego powodu cały projekt Vision jest udostępniany na tej samej licencji.
- Model YuNet (Shiqi Yu, OpenCV Zoo) jest udostępniany na licencji MIT; pełna treść licencji: https://github.com/opencv/opencv_zoo/blob/main/models/face_detection_yunet/LICENSE.
- Ikony Material Design Icons są używane jako wbudowane ścieżki wektorowe w `src/Vision.Desktop.Avalonia/Themes/Icons.axaml`.
