# Vision

[English](README.md) | **Polski**

Telefon z Androidem - albo dowolna kamerka - jako sprytniejsza kamera dla komputera z Windows lub Linuksem (Linux eksperymentalnie), z własnym tłem i 15 efektami teleportacji.

Vision przesyła obraz z aparatu telefonu przez sieć Wi-Fi do komputera, gdzie jest widoczny jako zwykła kamera („DirectShow Softcam” na Windows, kamera „Vision” z `v4l2loopback` na Linuksie) w Teams, Zoomie, Discordzie, OBS czy przeglądarce.

## Funkcje

- **Telefon jako kamerka** - obraz z przedniego lub tylnego aparatu, wybór rozdzielczości (480p, 720p, 1080p) i jakości obrazu.
- **Także kamery komputera** - wbudowana kamera laptopa albo kamerka USB też może być źródłem obrazu.
- **Automatyczne łączenie** - telefon sam znajduje komputer w sieci lokalnej, bez wpisywania adresu IP.
- **Kamera wirtualna** - obraz trafia do każdej aplikacji obsługującej kamery DirectShow. Aplikacja pokazuje, czy Teams, Zoom lub inna aplikacja właśnie jej używa.
- **Własne tło** - zdjęcie albo pętla wideo zamiast prawdziwego tła; wycinanie osoby działa na karcie graficznej (DirectML) albo na procesorze.
- **Teleportacja** - znikanie i pojawianie się z jednym z 15 efektów inspirowanych anime, komiksami i filmami (klawisz **T**).
- **Wyzwalanie gestem** - opcjonalnie teleportacja gestem dłoni zamiast klawisza: znak pokoju ✌️, otwarta dłoń 🖐️ lub kciuk w górę 👍, przytrzymany przez około pół sekundy. Domyślnie wyłączone.
- **Automatyczne aktualizacje** - aplikacja na Windows pobiera nowe wersje w tle i instaluje je po zamknięciu.
- **11 języków** - polski, angielski, francuski, niemiecki, hiszpański, portugalski, włoski, czeski, turecki, japoński i chiński uproszczony; zmiana bez restartu.

### Efekty teleportacji

| Efekt | Inspiracja |
|---|---|
| Instant Transmission | Dragon Ball Z |
| Karasu Bunshin | Naruto |
| Ranger Teleport (6 kolorów promienia) | Power Rangers |
| Kawarimi no Jutsu | Naruto |
| Kamui | Naruto |
| BAMF! | X-Men |
| Hiraishin no Jutsu | Naruto |
| Sling Ring | Doctor Strange |
| Shunshin no Jutsu | Naruto |
| Apparition | Harry Potter |
| Mjölnir | Thor |
| Speed Force | The Flash |
| Jack Out | The Matrix |
| Rinnegan | Naruto |
| Izanagi | Naruto |

## Wymagania

| | Minimum |
|---|---|
| Komputer (Windows) | Windows 10 lub 11, 64-bit |
| Komputer (Linux, eksperymentalnie) | Linux x64 (X11 albo Wayland przez XWayland), moduł jądra `v4l2loopback` |
| Telefon | Android 6.0 lub nowszy, z aparatem |
| Sieć | telefon i komputer w tej samej sieci lokalnej (Wi-Fi lub kabel + Wi-Fi) |
| Własne tło | zalecana karta graficzna z obsługą DirectX 12 |

## Instalacja

### Komputer (Windows)

1. Pobierz `Vision-Setup-<wersja>.exe` z zakładki [Releases](https://github.com/adamosmanski/Vision/releases).
2. Uruchom instalator. Windows może pokazać ostrzeżenie SmartScreen, bo instalator nie jest podpisany certyfikatem - wybierz **Więcej informacji → Uruchom mimo to**.
3. Instalator rejestruje kamerę wirtualną i dodaje reguły zapory dla sieci **prywatnych** (porty TCP 5000 i UDP 5001).

#### Aktualizacje

Od wersji 2.1.1 Vision aktualizuje się sam. Chwilę po uruchomieniu (a potem najwyżej raz na dobę) sprawdza zakładkę [Releases](https://github.com/adamosmanski/Vision/releases). Gdy pojawi się nowa wersja, nad paskiem stanu wyświetla się pasek, a instalator pobiera się w tle. Instaluje się po zamknięciu Vision albo od razu po kliknięciu **Zainstaluj teraz** - wtedy Vision sam uruchomi się ponownie. Windows za każdym razem prosi o uprawnienia administratora, bo instalator rejestruje kamerę wirtualną.

Przed uruchomieniem każdy pobrany instalator jest sprawdzany pod kątem rozmiaru i sumy SHA-256 opublikowanej na GitHubie. W **Ustawieniach → Aktualizacje** możesz wybrać *Pobieraj i instaluj automatycznie*, *Tylko powiadamiaj* lub *Nie sprawdzaj aktualizacji*, a także sprawdzić ręcznie przyciskiem **Sprawdź teraz**.

Wersje 2.1.0 i starsze nie zaktualizują się same - raz zainstaluj najnowszą wersję ręcznie.

### Komputer (Linux, eksperymentalnie)

1. Pobierz `Vision-<wersja>-x86_64.AppImage` z zakładki [Releases](https://github.com/adamosmanski/Vision/releases).
2. Nadaj plikowi prawo uruchamiania i raz skonfiguruj kamerę wirtualną oraz zaporę (system poprosi o hasło):
   ```bash
   chmod +x Vision-<wersja>-x86_64.AppImage
   ./Vision-<wersja>-x86_64.AppImage --setup-camera
   ./Vision-<wersja>-x86_64.AppImage --setup-firewall
   ```
3. Uruchom Vision, klikając dwukrotnie plik, albo poleceniem `./Vision-<wersja>-x86_64.AppImage`.

AppImage zawiera .NET i wszystkie biblioteki, więc nie trzeba niczego doinstalowywać. „Uruchamianie z systemem” działa także z AppImage – trzymaj plik w jednym miejscu (np. `~/Applications`). Automatyczne aktualizacje działają tylko na Windows - na Linuksie nowe wersje pobierasz z zakładki Releases. Szczegóły (budowanie ze źródeł, kamera wirtualna, rozwiązywanie problemów) są w [angielskim README](README.md#linux-port-experimental).

### Telefon

1. Pobierz `Vision-<wersja>.apk` z zakładki [Releases](https://github.com/adamosmanski/Vision/releases) bezpośrednio na telefon.
2. Otwórz plik i zezwól na instalację z tego źródła, gdy Android o to poprosi.

## Użycie

1. Uruchom **Vision** na komputerze.
2. Wybierz źródło obrazu na górnym pasku: **Telefon (Wi-Fi)** albo jedną z kamer komputera.
3. Dla telefonu: uruchom **Vision** na telefonie i dotknij **Połącz z komputerem**. Przy pierwszym połączeniu zezwól na dostęp do aparatu.
4. W Teams, Zoomie, Discordzie lub innej aplikacji wybierz kamerę **DirectShow Softcam** (Windows) albo **Vision** (Linux).

Po stronie komputera:

- Pływający pasek pod podglądem obraca (w lewo/w prawo), odbija lustrzanie i przywraca obraz wysyłany do kamery wirtualnej.
- **Tło** otwiera bibliotekę teł. **Dodaj tło…** kopiuje zdjęcie lub film do `%AppData%\Vision\Backgrounds`.
- Panel **Efekty specjalne** pozwala wybrać efekt teleportacji (oraz kolor promienia dla Ranger Teleport). Klawisz **T** go uruchamia. Z własnym tłem znikasz w nim; przy **Brak tła** lub **Rozmycie** kliknij najpierw **Uchwyć pusty pokój** i wyjdź z kadru w trakcie 3-sekundowego odliczania: Vision zapamięta zdjęcie pokoju dla danego źródła wideo (w folderze `Rooms` obok ustawień) i pokaże je, przy **Rozmycie** rozmyte, w miejscu, w którym byłeś. Przy **Brak tła** model usuwania tła działa tylko w trakcie efektu. Po obróceniu, odbiciu lub zmianie kadru uchwyć pokój ponownie. Tam też włączysz **Wyzwól gestem dłoni** i wybierzesz gest.
- **Ustawienia** - domyślne odbicie lustrzane dla źródeł, uruchamianie z Windows, start zminimalizowany, zapamiętywanie ostatniego tła i źródła, karta graficzna/procesor do usuwania tła, język oraz aktualizacje.
- Kropka na pasku stanu jest zielona, gdy źródło jest połączone; pigułka w prawym górnym rogu pokazuje, czy kamera wirtualna jest gotowa, czy w użyciu.

Na telefonie rozdzielczość, jakość i język są w **Ustawieniach** (ikona koła zębatego). Panel zamkniesz, zsuwając go w dół.

Podgląd w oknie pokazuje dokładnie to, co widzą inni. Po rozłączeniu źródła kamera wirtualna pokazuje czarny obraz zamiast zamrożonej klatki.

## Rozwiązywanie problemów

**Telefon nie znajduje komputera**
- Oba urządzenia muszą być w tej samej sieci. Sieci gości w routerach często blokują komunikację między urządzeniami.
- W Windowsie sieć musi być oznaczona jako **prywatna** (*Ustawienia → Sieć i Internet → właściwości sieci*), bo reguły zapory dotyczą tylko sieci prywatnych.
- Sprawdź, czy Vision działa na komputerze i czy jako źródło wybrany jest **Telefon (Wi-Fi)** - pasek stanu pokazuje „Czekam na telefon”.

**Kamera komputera: „używa jej inna aplikacja”**
- Kamera może być używana tylko przez jedną aplikację naraz. Wyłącz ją w Teams/Zoomie i wybierz tam **DirectShow Softcam**.
- Jeśli nie ma obrazu wcale, zezwól aplikacjom klasycznym na dostęp do kamery w *Ustawienia → Prywatność i zabezpieczenia → Kamera*.

**Aplikacja nie widzi kamery „DirectShow Softcam”**
- Zamknij aplikację (np. Discorda także z zasobnika systemowego) i uruchom ją ponownie — lista kamer jest odczytywana przy starcie.
- Aplikacje 32-bitowe nie widzą 64-bitowej kamery wirtualnej.

**Obraz klatkuje**
- Użyj sieci 5 GHz albo podłącz komputer kablem do routera.
- Obniż rozdzielczość lub jakość na telefonie.
- W ustawieniach baterii telefonu wyłącz ograniczenia dla Vision.

**Aktualizacja się nie instaluje**
- Przed instalacją Windows prosi o uprawnienia administratora (UAC). Jeśli wybierzesz **Nie**, aktualizacja zostanie odłożona - pasek wróci przy następnym uruchomieniu Vision.
- Sprawdź, czy w **Ustawieniach → Aktualizacje** nie jest wybrane *Nie sprawdzaj aktualizacji* i czy wersja nie została pominięta. **Sprawdź teraz** uwzględnia też pominięte wersje.

**Obraz zamarza po wygaszeniu ekranu telefonu**
- Android zatrzymuje aparat, gdy aplikacja przechodzi w tło. Vision nie pozwala ekranowi zgasnąć samoczynnie, ale ręczne zablokowanie telefonu przerwie przesyłanie.

## Budowanie ze źródeł

Wymagane: Visual Studio 2026 z obciążeniami **Programowanie aplikacji klasycznych .NET** i **Programowanie aplikacji wieloplatformowych .NET (MAUI)** oraz zestawem Android SDK. Wersja .NET SDK jest określona w `global.json`.

```bash
git clone https://github.com/adamosmanski/Vision.git
cd Vision
dotnet build Vision.slnx
dotnet test
```

Kamera wirtualna wymaga jednorazowej rejestracji Softcama (jako administrator):

```bash
regsvr32 third_party\softcam\softcam.dll
```

### Budowanie wydania

```powershell
dotnet publish src/Vision.Desktop.Windows -c Release -r win-x64 --self-contained true -o artifacts/pc
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" /DAppVersion=<wersja> installer\vision.iss
```

Instalator trafia do `artifacts/Vision-Setup-<wersja>.exe`. Wersja aplikacji na Windows jest ustawiona w `Directory.Build.props`, a aplikacji na Androida w `src/Vision.Mobile/Vision.Mobile.csproj`.

Żeby automatyczne aktualizacje znalazły nową wersję, wydanie na GitHubie musi zawierać plik o nazwie dokładnie `Vision-Setup-<wersja>.exe` i nie może być oznaczone jako pre-release.

AppImage na Linuksa (na Linuksie albo w WSL, z .NET 10 SDK i `curl`):

```bash
bash scripts/linux/build-appimage.sh <wersja>
```

Plik trafia do `artifacts/Vision-<wersja>-x86_64.AppImage`. Za pierwszym razem skrypt pobiera `appimagetool`.

### Struktura repozytorium

```
src/
  Vision.Protocol/   protokół wspólny dla telefonu i komputera (klatki, wykrywanie, porty)
  Vision.Desktop.Windows/ aplikacja Windows (WPF, MVVM): telefon i kamery komputera, kamera wirtualna, tła, efekty
  Vision.Mobile/     aplikacja Android (.NET MAUI, CameraX): przechwytywanie i wysyłanie obrazu
tests/               testy jednostkowe
tools/               narzędzia deweloperskie (np. Vision.TestSender: wysyła obraz testowy bez telefonu)
third_party/         biblioteki zewnętrzne dołączane do aplikacji
installer/           skrypt instalatora Windows
docs/                dokumentacja
```

### Jak to działa

```
Telefon (CameraX) → JPEG → TCP :5000 → FrameReceiver → FramePipeline → Softcam → Teams / Zoom / Discord
                                                         │
                                                         ├ FrameComposer: obrót, odbicie, kadr 1280×720
                                                         └ BackgroundCompositor: maska osoby (RVM), tło, teleportacja
```

Telefon znajduje komputer, rozsyłając zapytanie UDP na port 5001; komputer odpowiada numerem portu i swoją nazwą.

## Wsparcie

Vision jest darmowy i ma otwarty kod. Jeśli Ci się przydaje, możesz postawić mi kawę:

<a href="https://buycoffee.to/laos144" target="_blank"><img src="https://buycoffee.to/static/img/share/share-button-primary--pl.png" width="234" alt="Postaw kawę dla Laos144 na buycoffee.to"></a>

## Licencja

Vision jest udostępniany na licencji [GNU GPL v3.0](LICENSE).

Projekt korzysta z bibliotek i modeli innych autorów — szczegóły w [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
