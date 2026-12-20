# Komponenty zewnętrzne

Vision korzysta z poniższych bibliotek i modeli. Każdy z nich podlega własnej licencji; pełne treści licencji znajdują się w repozytoriach źródłowych podanych niżej.

## Dołączane do aplikacji Windows

| Komponent | Zastosowanie | Licencja | Źródło |
|---|---|---|---|
| Softcam | kamera wirtualna (filtr DirectShow) | MIT | https://github.com/tshino/softcam |
| Robust Video Matting (model `rvm_mobilenetv3_fp32.onnx`) | wycinanie osoby z tła | GPL-3.0 | https://github.com/PeterL1n/RobustVideoMatting |
| MediaPipe Hands ONNX (`palm_detection_full_inf_post_192x192.onnx`, `hand_landmark_sparse_Nx3x224x224.onnx`) | rozpoznawanie gestów dłoni | Apache-2.0 | https://github.com/PINTO0309/hand-gesture-recognition-using-onnx |
| YuNet (model `face_detection_yunet_2023mar.onnx`, OpenCV Zoo) | wykrywanie twarzy i oczu (efekt teleportacji Rinnegan) | MIT | https://github.com/opencv/opencv_zoo/tree/main/models/face_detection_yunet |
| ONNX Runtime (DirectML) | uruchamianie modeli AI | MIT | https://github.com/microsoft/onnxruntime |
| OpenCvSharp | obróbka obrazu i wideo | Apache-2.0 | https://github.com/shimat/opencvsharp |
| OpenCV | obróbka obrazu i wideo (biblioteka natywna) | Apache-2.0 | https://github.com/opencv/opencv |
| CommunityToolkit.Mvvm | MVVM | MIT | https://github.com/CommunityToolkit/dotnet |
| QRCoder | kod QR do parowania telefonu | MIT | https://github.com/codebude/QRCoder |
| Android Debug Bridge (adb, Android SDK Platform-Tools) | połączenie z telefonem przez kabel USB | Apache-2.0 | https://android.googlesource.com/platform/packages/modules/adb |
| Vortice.Windows (Vortice.Direct3D11, Vortice.DXGI) | wspólna tekstura Direct3D 11 dla wyjścia Spout2 | MIT | https://github.com/amerkoleci/Vortice.Windows |

Wyjście Spout2 jest własną implementacją protokołu współdzielenia tekstur Spout (https://spout.zeal.co, BSD-2-Clause) i nie zawiera kodu ani bibliotek Spout. Wtyczkę Spout2 do OBS (https://github.com/Off-World-Live/obs-spout2-plugin) instaluje użytkownik.

## Dołączane do aplikacji Linux i macOS

| Komponent | Zastosowanie | Licencja | Źródło |
|---|---|---|---|
| Avalonia UI | interfejs aplikacji (X11/Wayland przez XWayland, macOS) | MIT | https://github.com/AvaloniaUI/Avalonia |
| Inter (Avalonia.Fonts.Inter) | czcionka interfejsu | OFL-1.1 | https://github.com/rsms/inter |
| Material Design Icons | wektorowe ikony (ścieżki SVG) | Apache-2.0 / Pictogrammers Free License | https://github.com/Templarian/MaterialDesign-SVG |
| Robust Video Matting (model `rvm_mobilenetv3_fp32.onnx`) | wycinanie osoby z tła | GPL-3.0 | https://github.com/PeterL1n/RobustVideoMatting |
| Robust Video Matting (model `rvm_mobilenetv3_fp32_coreml.onnx`, wariant o stałych wymiarach dla CoreML) | wycinanie osoby z tła na macOS | GPL-3.0 | https://github.com/PeterL1n/RobustVideoMatting |
| YuNet (model `face_detection_yunet_2023mar.onnx`, OpenCV Zoo) | wykrywanie twarzy i oczu (efekt teleportacji Rinnegan) | MIT | https://github.com/opencv/opencv_zoo/tree/main/models/face_detection_yunet |
| ONNX Runtime (CPU / opcjonalnie CUDA, CoreML na macOS) | uruchamianie modeli AI | MIT | https://github.com/microsoft/onnxruntime |
| OpenCvSharp | obróbka obrazu i wideo | Apache-2.0 | https://github.com/shimat/opencvsharp |
| OpenCV (runtime linux-x64 i osx-arm64) | obróbka obrazu i wideo (biblioteka natywna) | Apache-2.0 | https://github.com/opencv/opencv |
| CommunityToolkit.Mvvm | MVVM | MIT | https://github.com/CommunityToolkit/dotnet |
| QRCoder | kod QR do parowania telefonu | MIT | https://github.com/codebude/QRCoder |
| Android Debug Bridge (adb, Android SDK Platform-Tools; tylko AppImage) | połączenie z telefonem przez kabel USB | Apache-2.0 | https://android.googlesource.com/platform/packages/modules/adb |

`v4l2loopback` jest zewnętrznym modułem jądra Linux instalowanym przez użytkownika (GPL-2.0, https://github.com/umlaeute/v4l2loopback) i nie jest dołączony do repozytorium.

OBS Virtual Camera (OBS Studio, GPL-2.0, https://obsproject.com) jest instalowana przez użytkownika na macOS i nie jest dołączona do aplikacji.

## Dołączane do aplikacji Android

| Komponent | Zastosowanie | Licencja | Źródło |
|---|---|---|---|
| .NET MAUI | interfejs aplikacji | MIT | https://github.com/dotnet/maui |
| AndroidX CameraX (powiązania .NET) | obsługa aparatu | Apache-2.0 / MIT | https://github.com/dotnet/android-libraries |
| ZXing.Net | skanowanie kodu QR do parowania | Apache-2.0 | https://github.com/micjahn/ZXing.Net |
| CommunityToolkit.Mvvm | MVVM | MIT | https://github.com/CommunityToolkit/dotnet |

## Uwagi

- `adb` nie jest przechowywany w repozytorium. Skrypty `scripts/windows/get-adb.ps1` i `scripts/linux/build-appimage.sh` pobierają Android SDK Platform-Tools od Google; plik `NOTICE.txt` z tej paczki jest dołączany obok `adb`.
- Softcam zawiera bibliotekę DirectShow Base Classes z Microsoft Windows Samples (licencja MIT).
- Model Robust Video Matting jest udostępniany na licencji GPL-3.0; z tego powodu cały projekt Vision jest udostępniany na tej samej licencji.
- Model YuNet (Shiqi Yu, OpenCV Zoo) jest udostępniany na licencji MIT; pełna treść licencji: https://github.com/opencv/opencv_zoo/blob/main/models/face_detection_yunet/LICENSE.
- Ikony Material Design Icons są używane jako wbudowane ścieżki wektorowe w `src/Vision.Desktop.Avalonia/Themes/Icons.axaml`.
