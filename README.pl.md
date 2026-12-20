# Vision
[![Downloads](https://img.shields.io/github/downloads/adamosmanski/Vision/total)](https://github.com/adamosmanski/Vision/releases)
[![Release](https://img.shields.io/github/v/release/adamosmanski/Vision?include_prereleases)](https://github.com/adamosmanski/Vision/releases)
[![License](https://img.shields.io/github/license/adamosmanski/Vision)](LICENSE)
[![AppImage](https://img.shields.io/badge/AppImage-catalog-1F6FEB?logo=linux&logoColor=white)](https://appimage.github.io/Vision/)
[![buycoffee.to](https://img.shields.io/badge/buycoffee.to-%E2%98%95-FFDD00)](https://buycoffee.to/laos144)


[English](README.md) | **Polski**

Telefon z Androidem - albo dowolna kamerka - jako sprytniejsza kamera dla komputera z Windows, Linuksem lub Makiem (Linux i macOS eksperymentalnie), z własnym tłem i 20 efektami teleportacji.

Vision przesyła obraz z aparatu telefonu przez sieć Wi-Fi do komputera, gdzie jest widoczny jako zwykła kamera („DirectShow Softcam” na Windows, kamera „Vision” z `v4l2loopback` na Linuksie, „OBS Virtual Camera” na macOS) w Teams, Zoomie, Discordzie, OBS czy przeglądarce.

## Funkcje

- **Telefon jako kamerka** - obraz z przedniego lub tylnego aparatu, wybór rozdzielczości (480p, 720p, 1080p) i jakości obrazu.
- **Także kamery komputera** - wbudowana kamera laptopa albo kamerka USB też może być źródłem obrazu.
- **Parowanie z komputerem** - telefon parujesz raz, skanując kod QR albo wpisując PIN; potem łączy się z Twoim komputerem sam, nawet gdy w tej samej sieci działają inne komputery z Vision (akademiki, biura). Bez wpisywania adresu IP.
- **Kabel USB** - zamiast Wi-Fi możesz połączyć telefon kablem; Vision sam ustawia połączenie (raz trzeba włączyć debugowanie USB).
- **Szyfrowany obraz** - obraz między telefonem a komputerem jest szyfrowany.
- **Stan telefonu** - poziom baterii i temperatura telefonu widoczne na komputerze.
- **Kamera wirtualna** - obraz trafia do każdej aplikacji obsługującej kamery DirectShow (Windows) albo `v4l2loopback` (Linux). Na Windows aplikacja pokazuje, czy Teams, Zoom lub inna aplikacja właśnie jej używa; na Linuksie status pokazuje, czy urządzenie kamery wirtualnej jest gotowe, brakuje go albo wystąpił błąd.
- **Własne tło** - zdjęcie albo pętla wideo zamiast prawdziwego tła. Wycinanie osoby działa na karcie graficznej (DirectML na Windows, opcjonalnie CUDA na Linuksie) albo na procesorze.
- **Tylko Ty na streamie** - tło „Kolor jednolity” zostawia w obrazie tylko Ciebie, gotowego do filtra Chroma Key w OBS. Na Windows wyjście Spout2 wysyła Cię z naprawdę przezroczystym tłem (zobacz [Vision w OBS](#vision-w-obs)).
- **Teleportacja** - znikanie i pojawianie się z jednym z 20 efektów inspirowanych anime, komiksami i filmami (klawisz **T**).
- **Wyzwalanie gestem** - opcjonalnie teleportacja gestem dłoni zamiast klawisza: znak pokoju ✌️, otwarta dłoń 🖐️ lub kciuk w górę 👍, przytrzymany przez około pół sekundy. Domyślnie wyłączone.
- **Pilot w telefonie** - gdy obie strony mają Vision 3.2, a na komputerze można się teleportować, telefon pokazuje wąski pilot: wybierzesz efekt teleportacji, włączysz losowy efekt i znikniesz albo pojawisz się prosto z telefonu.
- **Automatyczne aktualizacje** - aplikacja na Windows pobiera nowe wersje w tle i instaluje je po zamknięciu. Aplikacja na telefon też sama sprawdza nowe wersje i pobiera je do instalatora Androida.
- **Motyw jasny i ciemny** - na komputerze i telefonie, zgodnie z systemem albo do wyboru.
- **20 języków** - polski, angielski, francuski, niemiecki, hiszpański, portugalski (brazylijski), włoski, czeski, słowacki, węgierski, rumuński, niderlandzki, turecki, japoński, koreański, chiński uproszczony i tradycyjny, indonezyjski, wietnamski i hindi; zmiana bez restartu.

### Efekty teleportacji

| Efekt | Inspiracja |
|---|---|
| Instant Transmission | Dragon Ball Z |
| Karasu Bunshin | Naruto |
| Ranger Teleport (13 kolorów promienia, w tym tęczowy) | Power Rangers |
| Kawarimi no Jutsu | Naruto |
| Kamui | Naruto |
| Kamui 2 | Naruto |
| BAMF! (6 kolorów dymu) | X-Men |
| Hiraishin no Jutsu | Naruto |
| Sling Ring (5 miejsc widocznych w portalu albo własny obraz) | Doctor Strange |
| Shunshin no Jutsu | Naruto |
| Apparition | Harry Potter |
| Mjölnir | Thor |
| Speed Force | The Flash |
| Jack Out | The Matrix |
| Snap | Avengers: Infinity War |
| Suna Shunshin | Naruto |
| Glitch | - |
| Hologram | - |
| Wiązka kwantowa | - |
| Klony | - |

## Wymagania

| | Minimum |
|---|---|
| Komputer (Windows) | Windows 10 lub 11, 64-bit |
| Komputer (Linux, eksperymentalnie) | Linux x64 (X11 albo Wayland przez XWayland), .NET SDK 10.0.403 lub nowszy przy budowaniu ze źródeł (zobacz `global.json`) |
| Komputer (macOS, eksperymentalnie) | Mac z procesorem Apple, macOS 14 lub nowszy, [OBS Studio](https://obsproject.com) 30 lub nowsze (do kamery wirtualnej) |
| Telefon | Android 6.0 lub nowszy, z aparatem |
| Sieć | telefon i komputer w tej samej sieci lokalnej (Wi-Fi lub kabel + Wi-Fi) albo kabel USB |
| Połączenie USB | włączone debugowanie USB w opcjach programisty telefonu; na Windows niektóre telefony potrzebują sterownika USB producenta, na Linuksie reguł udev dla Androida (np. pakiet `android-sdk-platform-tools-common`) |
| Wersje | telefon 3.1 lub nowszy z komputerem 3.1 lub nowszym (pilot w telefonie wymaga 3.2 po obu stronach) |
| Własne tło (Windows) | zalecana karta graficzna z obsługą DirectX 12 |
| Własne tło (Linux) | domyślnie procesor; opcjonalnie build z CUDA albo środowisko NVIDIA CUDA dla karty graficznej |
| Własne tło (macOS) | karta graficzna przez CoreML, z automatycznym przejściem na procesor |
| Kamera wirtualna (Linux) | moduł jądra `v4l2loopback` (zobacz [Kamera wirtualna na Linuksie](#kamera-wirtualna-na-linuksie)) |

## Instalacja

### Komputer (Windows)

1. Pobierz `Vision-Setup-<wersja>.exe` z zakładki [Releases](https://github.com/adamosmanski/Vision/releases).
2. Uruchom instalator. Windows może pokazać ostrzeżenie SmartScreen, bo instalator nie jest podpisany certyfikatem - wybierz **Więcej informacji → Uruchom mimo to**.
3. Instalator rejestruje kamerę wirtualną i dodaje reguły zapory dla sieci **prywatnych** (porty TCP 5000 i UDP 5001).

#### Aktualizacje

Od wersji 2.1.1 Vision aktualizuje się sam. Chwilę po uruchomieniu (a potem najwyżej raz na dobę) sprawdza zakładkę [Releases](https://github.com/adamosmanski/Vision/releases). Gdy pojawi się nowa wersja, nad paskiem stanu wyświetla się pasek, a instalator pobiera się w tle. Instaluje się po zamknięciu Vision albo od razu po kliknięciu **Zainstaluj teraz** - wtedy Vision sam uruchomi się ponownie. Windows za każdym razem prosi o uprawnienia administratora, bo instalator rejestruje kamerę wirtualną.

Przed uruchomieniem każdy pobrany instalator jest sprawdzany pod kątem rozmiaru i sumy SHA-256 opublikowanej na GitHubie. W **Ustawieniach → Aktualizacje** możesz wybrać *Pobieraj i instaluj automatycznie*, *Tylko powiadamiaj* lub *Nie sprawdzaj aktualizacji*, a także sprawdzić ręcznie przyciskiem **Sprawdź teraz**.

Wersje 2.1.0 i starsze nie zaktualizują się same - raz zainstaluj najnowszą wersję ręcznie.

### Komputer (macOS, eksperymentalnie)

> **Rozwijane przez społeczność:** obsługę macOS dodał [laurilarjo](https://github.com/laurilarjo) i rozwija ją społeczność. Autor projektu nie ma Maca do testów, dlatego nie ma oficjalnych wersji na macOS, a zgłoszenia dotyczące Maca są obsługiwane w miarę możliwości.

Nie ma jeszcze gotowej wersji do pobrania - aplikację trzeba zbudować samodzielnie (zobacz [Budowanie i uruchamianie na macOS](#budowanie-i-uruchamianie-na-macos)). Telefon z Androidem łączy się z Makiem przez Wi-Fi tak samo jak na innych systemach (sparuj go w panelu **Telefon**). Do połączenia kablem USB raz zainstaluj `adb` poleceniem `brew install android-platform-tools` - w przeciwieństwie do Windows i Linuksa nie jest dołączony. Nie ma aplikacji na iPhone'a, ale iPhone może służyć jako kamera Maca przez funkcję Continuity Camera.

### Komputer (Linux, eksperymentalnie)

1. Pobierz `Vision-<wersja>-x86_64.AppImage` z zakładki [Releases](https://github.com/adamosmanski/Vision/releases).
2. Nadaj plikowi prawo uruchamiania i raz skonfiguruj kamerę wirtualną oraz zaporę (system poprosi o hasło):
   ```bash
   chmod +x Vision-<wersja>-x86_64.AppImage
   ./Vision-<wersja>-x86_64.AppImage --setup-camera
   ./Vision-<wersja>-x86_64.AppImage --setup-firewall
   ```
3. Uruchom Vision, klikając dwukrotnie plik, albo poleceniem `./Vision-<wersja>-x86_64.AppImage`.

AppImage zawiera .NET i wszystkie biblioteki, więc nie trzeba niczego doinstalowywać. „Uruchamianie z systemem” działa także z AppImage – trzymaj plik w jednym miejscu (np. `~/Applications`). Vision aktualizuje się sam tylko na Windows. Na Linuksie od wersji 3.1.0 AppImage zawiera informacje o aktualizacjach, więc [AppImageUpdate](https://github.com/AppImageCommunity/AppImageUpdate) albo [Gear Lever](https://flathub.org/apps/it.mijorus.gearlever) mogą go zaktualizować, pobierając tylko zmienione fragmenty; nowe wersje możesz też pobierać z zakładki Releases. Vision możesz też zbudować ze źródeł (zobacz [Budowanie i uruchamianie na Linuksie](#budowanie-i-uruchamianie-na-linuksie)). Więcej o kamerze wirtualnej w sekcji [Kamera wirtualna na Linuksie](#kamera-wirtualna-na-linuksie).

### Telefon

1. Pobierz `Vision-<wersja>.apk` z zakładki [Releases](https://github.com/adamosmanski/Vision/releases) bezpośrednio na telefon.
2. Otwórz plik i zezwól na instalację z tego źródła, gdy Android o to poprosi.

Od wersji 3.2 aplikacja na telefon sama znajduje nowe wersje (*Ustawienia → Aktualizacje*) i pobiera je za ciebie.

Vision 3.1 na telefonie działa tylko z Vision 3.1 lub nowszym na komputerze (i odwrotnie). Wersje 3.1 i 3.2 działają ze sobą w dowolnym połączeniu; pilot w telefonie wymaga 3.2 po obu stronach.

## Użycie

1. Uruchom **Vision** na komputerze.
2. Wybierz źródło obrazu na górnym pasku: **Telefon (Wi-Fi)** albo jedną z kamer komputera.
3. Dla telefonu: uruchom **Vision** na telefonie i dotknij **Połącz z komputerem**. Przy pierwszym połączeniu zezwól na dostęp do aparatu.
   - **Za pierwszym razem** sparuj telefon: na komputerze otwórz panel **Telefon** (ikona telefonu po lewej) i kliknij **Sparuj nowy telefon**. Na telefonie zeskanuj kod QR albo wybierz komputer z listy i wpisz PIN. Od tej pory telefon łączy się z tym komputerem sam.
   - **Przez USB**: raz włącz debugowanie USB (aplikacja na telefonie pokazuje jak w *Ustawienia → Kabel USB*), podłącz kabel i zezwól na debugowanie na telefonie. Vision połączy się sam.
4. W Teams, Zoomie, Discordzie lub innej aplikacji wybierz kamerę **DirectShow Softcam** (Windows), **Vision** (Linux) albo **OBS Virtual Camera** (macOS).

Po stronie komputera:

- Pływający pasek pod podglądem obraca (w lewo/w prawo), odbija lustrzanie i przywraca obraz wysyłany do kamery wirtualnej.
- **Tło** otwiera bibliotekę teł. **Dodaj tło…** kopiuje zdjęcie lub film do `%AppData%\Vision\Backgrounds` na Windows, `~/.config/Vision/Backgrounds` na Linuksie albo `~/Library/Application Support/Vision/Backgrounds` na macOS. **Kolor jednolity** zastępuje tło zielonym, niebieskim lub purpurowym dla OBS, **Wygładzanie krawędzi** zmiękcza krawędzie sylwetki, a **Wypełnienie sylwetki** sprawia, że ciemne ubranie nie robi się półprzezroczyste.
- Panel **Efekty specjalne** pozwala wybrać efekt teleportacji (oraz kolor promienia dla Ranger Teleport kolor dymu dla BAMF! albo miejsce widoczne w portalu Sling Ring). Klawisz **T** go uruchamia przy własnym tle (obraz, wideo albo kolor jednolity). Przy opcji **Brak tła** albo **Rozmycie** kliknij tam najpierw **Uchwyć pusty pokój** i wyjdź z kadru podczas 3-sekundowego odliczania: Vision zapamięta to zdjęcie pokoju osobno dla każdego źródła wideo (w folderze `Rooms` obok ustawień) i pokaże je zamiast Ciebie, przy opcji **Rozmycie** rozmyte. Przy opcji **Brak tła** model wycinania osoby działa tylko w trakcie efektu. Po obróceniu albo odbiciu obrazu uchwyć pokój ponownie. Tam też włączysz **Wyzwól gestem dłoni** i wybierzesz gest albo **Losowy efekt przy każdym zniknięciu** (pojawiasz się tym samym efektem). Każdy kafelek pokazuje krótki animowany podgląd swojego efektu.
- **Telefon** - parowanie (kod QR i PIN), sparowane telefony, połączenie USB oraz bateria i temperatura telefonu.
- **Ustawienia** - domyślne odbicie lustrzane dla źródeł, uruchamianie z systemem, start zminimalizowany, zapamiętywanie ostatniego tła i źródła, karta graficzna/procesor do usuwania tła, język oraz aktualizacje (Windows).
- Przycisk **słońce / księżyc** na lewym pasku przełącza motyw jasny i ciemny. Dopóki go nie użyjesz, Vision korzysta z motywu systemu.
- Kropka na pasku stanu jest zielona, gdy źródło jest połączone; pigułka w prawym górnym rogu pokazuje, czy kamera wirtualna jest gotowa, czy jej brakuje, czy wystąpił błąd (na Windows także, czy jest w użyciu).

Na telefonie w **Ustawieniach** (ikona koła zębatego) są: połączenie (automatyczne łączenie, wybór innego komputera, sparowane komputery), instrukcja USB, rozdzielczość, liczba klatek, jakość, motyw i język. Panel zamkniesz, zsuwając go w dół. Dotknij podglądu, aby ustawić ostrość, rozsuń na nim palce (albo użyj suwaka), aby przybliżyć, a **☾**, aby wygasić ekran podczas nadawania. Gdy telefon jest połączony z Vision 3.2, pod podglądem pojawia się pilot: wybierzesz efekt teleportacji i znikniesz albo się pojawisz prosto z telefonu. Jeśli telefon się nagrzeje albo bateria będzie słaba, pojawi się ostrzeżenie z propozycją obniżenia jakości. *Ustawienia → Aktualizacje* sprawdzają nowe wersje; gdy jakaś wyjdzie, pasek na górze pobierze ją i otworzy instalator Androida (za pierwszym razem Android poprosi o zgodę na instalowanie aplikacji z Vision).

Podgląd w oknie pokazuje dokładnie to, co widzą inni. Po rozłączeniu źródła kamera wirtualna pokazuje czarny obraz zamiast zamrożonej klatki.

Vision zapamiętuje ustawienia, rozmiar i położenie okna oraz ostatnio otwarty panel. Działa tylko jedna kopia programu: ponowne uruchomienie Vision przywraca już otwarte okno, także z zasobnika.

## Vision w OBS

Żeby pojawić się na tle gry albo sceny bez swojego pokoju:

1. W Vision otwórz **Tło** i wybierz **Kolor jednolity**. Wybierz kolor, którego nie ma na Twoim ubraniu (domyślnie zielony).
2. W OBS dodaj źródło **Urządzenie przechwytywania wideo** z kamerą Vision (**DirectShow Softcam** na Windows, **Vision** na Linuksie).
3. Kliknij źródło prawym przyciskiem → **Filtry** → dodaj **Chroma Key** z tym samym kolorem (*Typ koloru klucza*: zielony, niebieski albo magenta). Jeśli zostaje cienka obwódka, popraw *Podobieństwo*.

**Spout2 (Windows) – przezroczyste tło bez filtra:**

1. Zainstaluj [wtyczkę Spout2 do OBS](https://github.com/Off-World-Live/obs-spout2-plugin).
2. W Vision włącz **Ustawienia → Streaming (OBS) → Wysyłaj obraz przez Spout2** i wybierz tło **Kolor jednolity**.
3. W OBS dodaj źródło **Spout2 Capture** i wybierz nadawcę **Vision**.

Ze Spout2 krawędzie są gładkie (bez kolorowej obwódki we włosach), a efekty teleportacji, np. dym czy błyskawice, pozostają widoczne wokół Ciebie.

## Wersja na Linuksa (eksperymentalna)

> **Eksperymentalnie:** obsługa Linuksa jest nowa od Vision 3.0 i może mieć niedoróbki. Zgłaszaj problemy.

Aplikacja na Linuksa to pełnoprawna aplikacja Avalonia UI, która dzieli przenośny potok przetwarzania obrazu z aplikacją WPF na Windows. Używa tego samego protokołu co Windows, więc aplikacja na Androida i `tools/Vision.TestSender` działają z nią bez zmian.

Czym różni się od Windows:

- **Interfejs**: Avalonia 11 (`src/Vision.Desktop.Avalonia`) zamiast WPF; własny pasek tytułu zamiast `WindowChrome`; dołączona czcionka Inter z Noto Color Emoji jako zapasową oraz wektorowe ikony SVG zamiast Segoe Fluent Icons/MDL2 i Segoe UI Emoji; okno wyboru plików Avalonii (`StorageProvider`) zamiast `OpenFileDialog`. Działa na X11 oraz na pulpitach Wayland przez XWayland.
- **Wspólny rdzeń**: `src/Vision.Desktop.Core` (`net10.0`) zawiera odbiór i wykrywanie, potok klatek JPEG/ORB, tła, wszystkie 20 efektów teleportacji, gesty dłoni, wycinanie osoby, lokalizację, ustawienia i wspólny model widoku. Projekt WPF (`src/Vision.Desktop.Windows`) buduje aplikację na Windows z DirectShow i DirectML.
- **Kamera wirtualna**: urządzenie `v4l2loopback` `/dev/videoN` z `card_label="Vision"`, do którego obraz trafia jako YUYV (1280x720, 30 kl./s) z klatek BGR24 przez V4L2 `S_FMT` + `write(2)`. Brak urządzenia albo urządzenie, które nie jest loopbackiem lub ma złe uprawnienia, jest wyraźnie zgłaszane w pigułce statusu w prawym górnym rogu. `VISION_V4L2_DEVICE=/dev/videoN` zastępuje automatyczne wyszukiwanie. Wskaźnik użycia kamery z Windows (`scIsConnected`) na Linuksie nie występuje, bo `v4l2loopback` nie podaje wiarygodnej liczby odbiorców.
- **Kamery lokalne**: OpenCV `VideoCapture(index, VideoCaptureAPIs.V4L2)` z listą urządzeń z `/sys/class/video4linux`, z pominięciem wirtualnego urządzenia „Vision”, węzłów Softcama i węzłów metadanych (`index != 0`). OpenCV zwraca BGR24, które potok przyjmuje przez `FramePipeline.SubmitBgr`.
- **Wycinanie osoby GPU/CPU**: domyślny pakiet na Linuksa to ONNX Runtime na procesor. Ustawienie **Karta graficzna** próbuje użyć CUDA (build z `Microsoft.ML.OnnxRuntime.Gpu` przez `-p:UseOnnxCuda=true`) i przechodzi na procesor, gdy CUDA jest niedostępna; pasek stanu pokazuje aktywnego dostawcę (`CUDA` albo `CPU`, na Windows `DirectML`).
- **Uruchamianie z systemem**: zapisuje `~/.config/autostart/vision.desktop` (XDG autostart) z `Exec` wskazującym na uruchomioną aplikację, zamiast klucza rejestru Windows `HKCU\...\Run`.
- **Ustawienia i tła**: `~/.config/Vision/settings.json` i `~/.config/Vision/Backgrounds` (przez `SpecialFolder.ApplicationData`).
- **Zapora**: otwórz TCP 5000 (klatki) i UDP 5001 (wykrywanie) przez ufw albo firewalld; na Windows robi to instalator.

## Wersja na macOS (eksperymentalna)

> **Eksperymentalnie i rozwijane przez społeczność:** obsługa macOS jest nowa, działa tylko na Makach z procesorem Apple i nie jest testowana przez autora projektu.

Aplikacja na Maca to ta sama aplikacja Avalonia co na Linuksie (`src/Vision.Desktop.Avalonia`); `HostPlatform` przy starcie wybiera moduły dla macOS albo Linuksa.

- **Natywny pomocnik**: `Mac/Native/visionmac.m` jest kompilowany do `libvisionmac.dylib` przez `clang` (wystarczą Xcode Command Line Tools) w ramach zwykłego builda i daje aplikacji małe API w C do AVFoundation, CoreMediaIO, ServiceManagement i Carbon.
- **Kamery lokalne**: przechwytywanie przez AVFoundation, więc działają wbudowane kamery i iPhone przez Continuity Camera. Przy pierwszym użyciu macOS prosi o dostęp do kamery.
- **Kamera wirtualna**: klatki trafiają do strumienia **OBS Virtual Camera**, więc OBS musi być zainstalowany (wersja 30 lub nowsza), a jego rozszerzenie kamery raz zatwierdzone (*Ustawienia systemowe → Ogólne → Rzeczy otwierane podczas logowania i rozszerzenia → Rozszerzenia kamery*). OBS nie musi być uruchomiony. Jeśli Vision był uruchomiony przed zatwierdzeniem, uruchom go ponownie.
- **Połączenie z telefonem**: na macOS port TCP 5000 zajmuje odbiornik AirPlay, więc Vision nasłuchuje na 5002 (potem 5003, potem dowolnym wolnym porcie) i podaje telefonowi właściwy port w odpowiedzi na wykrywanie.
- **Wycinanie osoby**: ONNX Runtime 1.32 z dostawcą CoreML na kopii modelu o stałym rozmiarze (`rvm_mobilenetv3_fp32_coreml.onnx`, tworzonej przez `tools/make_coreml_model.py`). Przy pierwszym użyciu model się kompiluje, co może potrwać kilka sekund; w testach kolejne uruchomienia były znacznie szybsze. Gesty działają na procesorze.
- **Skrót i autostart**: Ctrl+Option+Shift+T przez Carbon (bez uprawnień dostępności); „Uruchamianie z systemem” używa elementu logowania i działa tylko z aplikacji `.app`.

## Budowanie i uruchamianie na macOS

Wymagane: Mac z procesorem Apple, .NET SDK 10.0.403 lub nowszy, Xcode Command Line Tools (`xcode-select --install`) i OBS Studio.

```bash
dotnet test Vision.Avalonia.slnx
dotnet run --project src/Vision.Desktop.Avalonia
```

Aplikacja do uruchamiania dwuklikiem (potrzebna, żeby prośba o dostęp do kamery pokazywała nazwę Vision, oraz do „Uruchamiania z systemem”):

```bash
installer/macos/build-app.sh   # tworzy artifacts/mac/Vision.app i archiwum zip, podpisane ad hoc
```

Aplikacja nie jest notaryzowana. Jeśli udostępnisz archiwum zip, odbiorca musi ją dopuścić w *Ustawienia systemowe → Prywatność i ochrona* albo możesz ją podpisać certyfikatem przez `CODESIGN_IDENTITY`.

Do połączenia z telefonem kablem USB zainstaluj `adb` poleceniem `brew install android-platform-tools` (Vision znajdzie go też w `ANDROID_HOME` albo `~/Library/Android/sdk`).

Bez telefonu otwórz panel **Telefon**, kliknij **Sparuj nowy telefon** i wyślij obraz testowy poleceniem `dotnet run --project tools/Vision.TestSender -- <ip-maca> test.jpg 5002 <PIN>` (użyj portu pokazanego w aplikacji); z adresem `127.0.0.1` PIN nie jest potrzebny.

## Budowanie i uruchamianie na Linuksie

Wymagany .NET SDK 10.0.403 lub nowszy; `global.json` wskazuje `10.0.403` z `rollForward: latestFeature`. Rozwiązanie dla Linuksa pomija `Vision.Mobile` (workload MAUI Android nie jest potrzebny) i projekt WPF na Windows.

```bash
dotnet build Vision.Avalonia.slnx
dotnet test tests/Vision.Protocol.Tests/Vision.Protocol.Tests.csproj
dotnet test tests/Vision.Desktop.Core.Tests/Vision.Desktop.Core.Tests.csproj
dotnet run --project src/Vision.Desktop.Avalonia
```

Okno wyboru folderu i tła wymaga portalu pulpitu albo okna wyboru plików GTK (Avalonia `StorageProvider`); w minimalistycznych menedżerach okien zainstaluj `xdg-desktop-portal` z pasującym backendem.

Opcjonalny build z wycinaniem osoby przez CUDA (używa `Microsoft.ML.OnnxRuntime.Gpu` zamiast pakietu na procesor i najpierw próbuje CUDA):

```bash
dotnet build src/Vision.Desktop.Avalonia/Vision.Desktop.Avalonia.csproj -p:UseOnnxCuda=true
```

Jeśli CUDA nie jest dostępna w trakcie działania, Vision pokazuje na pasku stanu dostawcę `CPU` i działa dalej.

Weryfikacja bez interfejsu nie wymaga okna, kamery ani sesji pulpitu. Otwiera prawdziwy odbiornik TCP na tymczasowym porcie loopback, łączy się jak telefon przez USB, wysyła JPEG przez tę samą szyfrowaną sesję co `tools/Vision.TestSender`, przepuszcza go przez dekodowanie JPEG → kadr 1280x720 → wycinanie osoby RVM → nałożenie tła → efekt teleportacji i zapisuje PNG 1280x720: podaną ścieżkę w połowie teleportacji oraz pliki `-idle` i `-hidden` sprzed niej i z chwili, gdy Cię nie ma. `--background none --room <obraz>` sprawdza **Brak tła** z tym obrazem jako uchwyconym pustym pokojem: klatki bez efektu przechodzą nietknięte (wynik podaje, czy wycinanie działało przed efektem), a teleportacja pokazuje pokój:

```bash
# dowolny obraz testowy; --background jest opcjonalne (domyślnie wbudowane czarne tło)
dotnet run --project src/Vision.Desktop.Avalonia -- \
  --headless-verify /tmp/test.jpg /tmp/vision-out.png \
  --background /tmp/background.png --teleport blink

# Brak tła, teleportacja na tle zdjęcia pustego pokoju
dotnet run --project src/Vision.Desktop.Avalonia -- \
  --headless-verify /tmp/test.jpg /tmp/vision-none.png \
  --background none --room /tmp/room.png
```

Dodaj `--gpu`, żeby sprawdzić ścieżkę z kartą graficzną i przejściem na procesor. Syntetyczny JPEG i tło możesz utworzyć przez ffmpeg:

```bash
ffmpeg -f lavfi -i testsrc=size=640x480 -frames:v 1 /tmp/test.jpg
ffmpeg -f lavfi -i color=c=0x1E8CB4:s=1280x720 -frames:v 1 /tmp/background.png
```

## Kamera wirtualna na Linuksie

Kamera wirtualna na Linuksie to urządzenie `v4l2loopback` z etykietą `Vision`. Aplikacja znajduje je, odczytując `/sys/class/video4linux/video*/name`; po uruchomieniu poniższego skryptu domyślnym urządzeniem jest `/dev/video10`.

Uruchom skrypt konfiguracyjny jako zwykły użytkownik przez `sudo` (skrypt instaluje pakiety, zapisuje `/etc/modprobe.d/vision-v4l2loopback.conf`, ładuje moduł i wypisuje `v4l2-ctl --list-devices`):

```bash
sudo scripts/linux/setup-v4l2loopback.sh
```

Albo wykonaj kroki ręcznie (przykład dla Ubuntu/Debiana):

```bash
sudo apt install v4l2loopback-dkms v4l2loopback-utils v4l-utils
echo 'options v4l2loopback video_nr=10 card_label="Vision" exclusive_caps=0' | \
  sudo tee /etc/modprobe.d/vision-v4l2loopback.conf
sudo modprobe v4l2loopback
v4l2-ctl --list-devices
```

Żeby załadować moduł tylko do następnego restartu, bez pliku konfiguracyjnego:

```bash
sudo modprobe v4l2loopback video_nr=10 card_label="Vision" exclusive_caps=0
```

**Secure Boot**: moduł `v4l2loopback` zbudowany przez DKMS musi być podpisany, żeby jądro go załadowało. Na Ubuntu/Mincie zarejestruj klucz MOK, gdy poprosi o to `v4l2loopback-dkms` (albo uruchom `sudo update-secureboot-policy --enroll-key` / `sudo mokutil --import /var/lib/shim-signed/mok/MOK.der`, potem zrestartuj komputer i potwierdź w niebieskim menedżerze MOK). Sprawdź załadowanie przez `lsmod | grep v4l2loopback` i `modinfo v4l2loopback | grep -E 'signer|vermagic'`. Jeśli `modprobe` kończy się błędem „Key was rejected by service”, moduł nie jest podpisany ani zarejestrowany dla Secure Boot.

Sprawdź uprawnienia i etykietę urządzenia:

```bash
ls -l /dev/video10
cat /sys/class/video4linux/video10/name
groups "$USER"    # w razie potrzeby dodaj się do grupy video: sudo usermod -aG video "$USER"
```

Po wylogowaniu i ponownym zalogowaniu uruchom Vision; pigułka w prawym górnym rogu powinna pokazywać „Kamera wirtualna gotowa”. Gdy Vision nadaje, sprawdź, czy inna aplikacja może odebrać obraz:

```bash
v4l2-ctl --list-devices
ffplay -f v4l2 -i /dev/video10
# albo: ffmpeg -f v4l2 -i /dev/video10 -frames:v 1 /tmp/capture.png
```

Jeśli urządzenie ma inną nazwę, wskaż je Vision wprost:

```bash
VISION_V4L2_DEVICE=/dev/video10 dotnet run --project src/Vision.Desktop.Avalonia
```

## Zapora na Linuksie

Otwórz porty protokołu telefonu (TCP 5000 dla klatek JPEG, UDP 5001 dla wykrywania). Skrypt pomocniczy sam wykrywa aktywny ufw albo firewalld:

```bash
sudo scripts/linux/configure-firewall.sh
```

Ręcznie przez ufw:

```bash
sudo ufw allow 5000/tcp
sudo ufw allow 5001/udp
sudo ufw status
```

Ręcznie przez firewalld:

```bash
sudo firewall-cmd --permanent --add-port=5000/tcp
sudo firewall-cmd --permanent --add-port=5001/udp
sudo firewall-cmd --reload
sudo firewall-cmd --list-ports
```

## Rozwiązywanie problemów

### Windows

**Telefon nie znajduje komputera**
- Oba urządzenia muszą być w tej samej sieci. Sieci gości w routerach często blokują komunikację między urządzeniami.
- W Windowsie sieć musi być oznaczona jako **prywatna** (*Ustawienia → Sieć i Internet → właściwości sieci*), bo reguły zapory dotyczą tylko sieci prywatnych.
- Sprawdź, czy Vision działa na komputerze i czy jako źródło wybrany jest **Telefon (Wi-Fi)** - pasek stanu pokazuje „Czekam na telefon”.

**Telefon podłączony kablem nie jest wykrywany**
- Włącz na telefonie debugowanie USB i zezwól na debugowanie tego komputera, gdy telefon o to zapyta.
- Panel Telefon pokazuje stan USB. Jeśli mimo podłączonego kabla telefon nie jest widoczny, zainstaluj sterownik USB producenta telefonu (np. Samsung USB Driver albo Google USB Driver dla Pixeli).
- Użyj kabla do transmisji danych – niektóre kable tylko ładują.

**Telefon pisze, że komputer odrzucił połączenie**
- „Nie jest sparowany”: sparuj telefon ponownie w panelu **Telefon** (*Sparuj nowy telefon*).
- „Nieprawidłowy PIN lub kod”: PIN zmienia się po 5 błędnych próbach i wygasa po 5 minutach – użyj aktualnego.

**Kamera komputera: „używa jej inna aplikacja”**
- Kamera może być używana tylko przez jedną aplikację naraz. Wyłącz ją w Teams/Zoomie i wybierz tam **DirectShow Softcam**.
- Jeśli nie ma obrazu wcale, zezwól aplikacjom klasycznym na dostęp do kamery w *Ustawienia → Prywatność i zabezpieczenia → Kamera*.

**Aplikacja nie widzi kamery „DirectShow Softcam”**
- Zamknij aplikację (np. Discorda także z zasobnika systemowego) i uruchom ją ponownie - lista kamer jest odczytywana przy starcie.
- Aplikacje 32-bitowe nie widzą 64-bitowej kamery wirtualnej.

### macOS

**Pigułka kamery wirtualnej pokazuje „Brak kamery wirtualnej”**
- Zainstaluj OBS Studio 30 lub nowsze, uruchom je raz i zatwierdź jego rozszerzenie kamery w *Ustawienia systemowe → Ogólne → Rzeczy otwierane podczas logowania i rozszerzenia → Rozszerzenia kamery*, a potem uruchom ponownie Vision.
- Sprawdź, czy **OBS Virtual Camera** jest widoczna jako kamera w innej aplikacji (np. FaceTime).

**Brak obrazu z kamery komputera**
- Zezwól Vision na dostęp w *Ustawienia systemowe → Prywatność i ochrona → Kamera*. Gdy Vision jest uruchomiony z terminala, uprawnienie dotyczy aplikacji terminala.

### Linux

**Pigułka kamery wirtualnej pokazuje „Brak kamery wirtualnej”**
- Załaduj `v4l2loopback` z `card_label="Vision"`: `sudo scripts/linux/setup-v4l2loopback.sh` albo ręcznymi poleceniami powyżej.
- Sprawdź `v4l2-ctl --list-devices` i `cat /sys/class/video4linux/video*/name`. Jeśli inny proces zmienił etykietę, użyj `VISION_V4L2_DEVICE=/dev/videoN`.
- Sprawdź `ls -l /dev/videoN` i `groups "$USER"`; dodaj użytkownika do grupy `video` poleceniem `sudo usermod -aG video "$USER"` i zaloguj się ponownie.
- Przy włączonym Secure Boot podpisz i zarejestruj moduł DKMS (zobacz [Kamera wirtualna na Linuksie](#kamera-wirtualna-na-linuksie)).
- Gdy urządzenie istnieje, ale nie jest urządzeniem `v4l2loopback` albo nie da się go otworzyć, pigułka statusu pokazuje konkretny błąd sterownika lub uprawnień.

**Telefon nie znajduje komputera z Linuksem albo nie może się połączyć**
- Otwórz porty zapory wymienione w sekcji [Zapora na Linuksie](#zapora-na-linuksie).
- Oba urządzenia muszą być w tej samej podsieci lokalnej; sieci gości i izolacja klientów blokują rozgłaszanie wykrywania.
- Sprawdź, czy Vision działa i pokazuje **Telefon (Wi-Fi)**. Wyślij klatki testowe bez telefonu:
  ```bash
  dotnet run --project tools/Vision.TestSender -- 127.0.0.1 /ścieżka/do/test.jpg
  ```
  Z innego komputera podaj port i PIN pokazany po kliknięciu **Sparuj nowy telefon**: `-- <ip-komputera> test.jpg 5000 <PIN>`. Pasek stanu powinien zmienić się na „Połączono z ...”, a podgląd powinien się odświeżyć. Protokół jest taki sam jak na Windows.

**Kamera lokalna się nie pojawia albo pokazuje „nie udało się otworzyć kamery”**
- Aplikacja wyszukuje kamery w `/sys/class/video4linux/video*/name` i pomija wirtualne urządzenie „Vision”, węzły Softcama i węzły metadanych (`index != 0`). Sprawdź listę przez `v4l2-ctl --list-devices`.
- Upewnij się, że Twój użytkownik może odczytać urządzenie kamery (grupa `video`) i że nie używa go inna aplikacja.
- Jeśli po podłączeniu kamerki lista jest nieaktualna, kliknij przycisk odświeżania na górnym pasku.

**Wybrana karta graficzna, ale status pokazuje „Model gotowy (CPU)”**
- Domyślny pakiet na Linuksa działa tylko na procesorze. Zbuduj z `-p:UseOnnxCuda=true`, żeby użyć `Microsoft.ML.OnnxRuntime.Gpu`, i upewnij się, że biblioteki NVIDIA CUDA są dostępne (`nvidia-smi`). Jeśli dostawcy CUDA nie da się uruchomić, Vision przechodzi na procesor i pokazuje `CPU`.

**Sesja Wayland**
- Avalonia 11 na Linuksie używa backendu X11; na pulpitach Wayland działa przez XWayland. Upewnij się, że `xwayland` jest zainstalowany i włączony (standard w GNOME, KDE Plasma i sesjach Xfce/Wayland) oraz że zmienna `DISPLAY` jest ustawiona.

**Czcionki i emoji**
- Interfejs ma wbudowaną czcionkę Inter. Zainstaluj `fonts-noto-color-emoji`, jeśli Twoja dystrybucja jej nie zawiera; ikony teleportacji są wektorowe i nie zależą od czcionki emoji, ale etykieta wsparcia (kawa) korzysta z zapasowej czcionki emoji.

**Obraz klatkuje albo się zawiesza**
- Użyj sieci 5 GHz albo podłącz komputer kablem do routera.
- Obniż rozdzielczość lub jakość na telefonie.
- W ustawieniach baterii telefonu wyłącz ograniczenia dla Vision.

**Aktualizacja się nie instaluje**
- Przed instalacją Windows prosi o uprawnienia administratora (UAC). Jeśli wybierzesz **Nie**, aktualizacja zostanie odłożona - pasek wróci przy następnym uruchomieniu Vision.
- Sprawdź, czy w **Ustawieniach → Aktualizacje** nie jest wybrane *Nie sprawdzaj aktualizacji* i czy wersja nie została pominięta. **Sprawdź teraz** uwzględnia też pominięte wersje.

**Obraz zamarza po wygaszeniu ekranu telefonu**
- Android zatrzymuje aparat, gdy aplikacja przechodzi w tło. Vision nie pozwala ekranowi zgasnąć samoczynnie, ale ręczne zablokowanie telefonu przerwie przesyłanie.

## Budowanie ze źródeł

Wymagane (Windows): Visual Studio 2026 z obciążeniami **Programowanie aplikacji klasycznych .NET** i **Programowanie aplikacji wieloplatformowych .NET (MAUI)** oraz zestawem Android SDK. Wersja .NET SDK jest określona w `global.json`.

```bash
git clone https://github.com/adamosmanski/Vision.git
cd Vision
dotnet build Vision.slnx
dotnet test
```

Na Linuksie użyj `Vision.Avalonia.slnx` jak w sekcji [Budowanie i uruchamianie na Linuksie](#budowanie-i-uruchamianie-na-linuksie), a na macOS jak w sekcji [Budowanie i uruchamianie na macOS](#budowanie-i-uruchamianie-na-macos).

Kamera wirtualna na Windows wymaga jednorazowej rejestracji Softcama (jako administrator):

```bash
regsvr32 third_party\softcam\softcam.dll
```

### Budowanie wydania

```powershell
dotnet publish src/Vision.Desktop.Windows -c Release -r win-x64 --self-contained true -o artifacts/pc
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" /DAppVersion=<wersja> installer\vision.iss
```

Przed pierwszym buildem wydania pobierz `adb` do połączenia USB (nie jest przechowywany w repozytorium):

```powershell
powershell -ExecutionPolicy Bypass -File scripts\windows\get-adb.ps1
```

Instalator trafia do `artifacts/Vision-Setup-<wersja>.exe`. Wersja aplikacji na komputery jest ustawiona w `Directory.Build.props`, a aplikacji na Androida w `src/Vision.Mobile/Vision.Mobile.csproj`.

Żeby automatyczne aktualizacje znalazły nową wersję, wydanie na GitHubie musi zawierać plik o nazwie dokładnie `Vision-Setup-<wersja>.exe` i nie może być oznaczone jako pre-release.

AppImage na Linuksa (na Linuksie albo w WSL, z .NET 10 SDK i `curl`):

```bash
bash scripts/linux/build-appimage.sh <wersja>
```

Plik trafia do `artifacts/Vision-<wersja>-x86_64.AppImage`, obok niego powstaje `Vision-<wersja>-x86_64.AppImage.zsync` – wrzuć oba do wydania, żeby działały aktualizacje AppImage. Za pierwszym razem skrypt pobiera `appimagetool` i `adb`; potrzebuje `python3` i `libatomic1`.

#### Budowanie AppImage w WSL (Windows)

Jednorazowo, w PowerShellu jako administrator: `wsl --install -d Ubuntu-24.04 --location E:\WSL\Ubuntu` (dowolny dysk z wolnym miejscem). Potem w terminalu Ubuntu:

```bash
sudo apt update && sudo apt install -y curl rsync file libicu-dev libatomic1 python3
curl -sSL https://dot.net/v1/dotnet-install.sh -o dotnet-install.sh && bash dotnet-install.sh --channel 10.0
echo 'export DOTNET_ROOT=$HOME/.dotnet' >> ~/.bashrc && echo 'export PATH=$HOME/.dotnet:$PATH' >> ~/.bashrc && source ~/.bashrc
```

Przy każdym wydaniu (podmień ścieżkę do repozytorium i numer wersji):

```bash
rsync -a --delete --exclude bin --exclude obj --exclude .vs --exclude artifacts /mnt/e/Projekty/Vision/ ~/vision/
cd ~/vision && bash scripts/linux/build-appimage.sh <wersja>
cp artifacts/Vision-<wersja>-x86_64.AppImage* /mnt/e/Projekty/Vision/artifacts/
```

Ubuntu z WSL usuwaj poleceniem `wsl --unregister Ubuntu-24.04`, a nie przez kasowanie folderu.

APK na Androida (Windows, PowerShell; keystore i hasło zostają poza repozytorium):

```powershell
$env:VISION_KEYSTORE = "C:\ścieżka\do\vision.keystore"
$env:VISION_KEY_PASS = [Net.NetworkCredential]::new('', (Read-Host 'Haslo keystore' -AsSecureString)).Password
$android = "C:\Program Files (x86)\Microsoft Visual Studio\Shared\Android"
dotnet publish src\Vision.Mobile\Vision.Mobile.csproj -c Release -f net10.0-android -o artifacts\android `
  -p:AndroidSdkDirectory="$android\android-sdk" -p:JavaSdkDirectory="$android\openjdk\<folder-jdk>"
Copy-Item artifacts\android\com.adamosmanski.vision-Signed.apk artifacts\Vision-<wersja>.apk
Remove-Item Env:VISION_KEY_PASS
```

Ścieżki do Android SDK i JDK znajdziesz w Visual Studio w *Narzędzia → Opcje → Xamarin → Android Settings*. Każde wydanie musi być podpisane tym samym keystore, inaczej telefony odrzucą aktualizację.

### Struktura repozytorium

```
src/
  Vision.Protocol/        protokół wspólny dla telefonu i komputera (parowanie, szyfrowana sesja, wykrywanie, porty)
  Vision.Desktop.Core/    przenośny potok dla aplikacji na komputery (sieć, obraz, efekty, tła, wycinanie osoby, lokalizacja, ustawienia, obsługa V4L2/v4l2loopback na Linuksie)
  Vision.Desktop.Windows/ aplikacja Windows (WPF, MVVM): kamery WinRT, kamera wirtualna DirectShow, wycinanie osoby przez DirectML
  Vision.Desktop.Avalonia/ aplikacja Linux i macOS (Avalonia, MVVM): kamery V4L2 / AVFoundation, kamera wirtualna v4l2loopback / OBS, autostart
  Vision.Mobile/          aplikacja Android (.NET MAUI, CameraX): przechwytywanie i wysyłanie obrazu
tests/                    testy jednostkowe (protokół oraz rdzeń i potok bez interfejsu)
tools/                    narzędzia deweloperskie (np. Vision.TestSender: wysyła obraz testowy bez telefonu)
third_party/              biblioteki zewnętrzne dołączane do aplikacji na Windows
installer/                skrypt instalatora Windows i skrypt budujący aplikację na macOS
scripts/linux/            skrypty pomocnicze dla Linuksa (v4l2loopback, zapora) i budowanie AppImage
scripts/windows/          skrypty pomocnicze dla Windows (pobieranie adb do połączenia USB)
```

### Jak to działa

```
Telefon (CameraX) → JPEG → szyfrowany TCP :5000 (Wi-Fi lub USB przez adb) → FrameReceiver → FramePipeline → Softcam / v4l2loopback → Teams / Zoom / Discord
                                                         │
                                                         ├ FrameComposer: obrót, odbicie, kadr 1280×720
                                                         └ BackgroundCompositor: maska osoby (RVM), tło, teleportacja
```

Telefon znajduje komputery, rozsyłając zapytanie UDP na port 5001; każdy komputer odpowiada swoim identyfikatorem, nazwą, portem i informacją, czy parowanie jest włączone. Każde połączenie zaczyna się od uzgodnienia kluczy (ECDH) i potwierdzenia wspólnego sekretu (HMAC): zapisanego klucza parowania, sekretu z kodu QR, PIN-u albo – tylko lokalnie na komputerze – klucza USB. Dalej sesja jest szyfrowana AES-GCM. Po parowaniu kodem QR, PIN-em lub przez USB komputer przesyła telefonowi losowy 256-bitowy klucz parowania, który zapamiętują obie strony.

## Wsparcie

Vision jest darmowy i ma otwarty kod. Jeśli Ci się przydaje, możesz postawić mi kawę:

<a href="https://buycoffee.to/laos144" target="_blank"><img src="https://buycoffee.to/static/img/share/share-button-primary--pl.png" width="234" alt="Postaw kawę dla Laos144 na buycoffee.to"></a>

## Licencja

Vision jest udostępniany na licencji [GNU GPL v3.0](LICENSE).

Projekt korzysta z bibliotek i modeli innych autorów - szczegóły w [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
