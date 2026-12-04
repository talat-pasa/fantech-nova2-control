# NOVA Control

**A DS4Windows-style companion app for the Fantech Nova II (WGP16) gamepad on Windows.**
Plug the controller in over USB or Bluetooth and it shows up in games as a single Xbox 360 controller. No extra steps.

[Türkçe açıklama aşağıda ↓](#türkçe)

> Independent, unofficial project. Not affiliated with, endorsed by or supported by Fantech.

![NOVA Control: Xbox 360 output, lighting and controller settings](docs/promo.gif)

▶ [Watch the 35-second video on YouTube](https://youtu.be/bCLAExCrnuc)

## Features

- **Automatic Xbox 360 output.** The Nova II (PS4 mode) becomes a virtual Xbox 360 controller as soon as it connects over USB or Bluetooth, and the app starts with Windows.
- **One controller in games.** The physical pad is hidden from games with HidHide, so games don't see it twice. It is visible again when the app quits.
- **Light bar.** Colour palette and brightness, applied automatically on reconnect.
- **Rumble.** In-game rumble is passed to the Nova II over USB and Bluetooth, with three strengths.
- **Profiles.** Per-profile stick dead zones, response curve (linear / precise / fast), trigger start point and button remapping.
- **Notifications.** Connect and disconnect messages in the notification area.
- **Türkçe / English** interface.

![Controller settings](docs/settings-en.png)

## Download and install

1. Download `NovaControl-Setup-x.y.exe` from [Releases](https://github.com/talat-pasa/fantech-nova2-control/releases/latest).
2. Run it. If they are missing, it also installs the two drivers the app needs: [ViGEmBus](https://github.com/nefarius/ViGEmBus) (virtual Xbox 360 controller) and [HidHide](https://github.com/nefarius/HidHide) (hides the physical controller). If HidHide was just installed, restart once.
3. Put the Nova II in **PS4 mode** and connect it over USB or pair it in Windows Bluetooth settings.

The first time, the app asks once for administrator permission to hide the physical controller from games. It does not ask again.

The setup is not code-signed, so Windows SmartScreen may warn about an unknown publisher: choose **More info → Run anyway**.

A portable zip is also available. With it you install ViGEmBus yourself, and the physical controller is **not** hidden from games: the hiding step runs with administrator rights through a scheduled task, so for security it only works for the copy installed in Program Files (a copy in a user-writable folder could be swapped by another program to skip UAC).

**Requirements:** Windows 10 or 11, 64-bit.

## Known limits

- The two back buttons send no data to the computer; program them on the controller itself.
- The controller does not report a real battery level, so the app cannot show one.

## Building from source

Everything builds with the C# compiler that ships with Windows (.NET Framework 4.x); no Visual Studio needed.

```powershell
# App only → NovaControl.exe
powershell -ExecutionPolicy Bypass -File Kaynak\Derle.ps1

# App + setup + portable zip → Yayin\  (needs Inno Setup 6 and the driver installers, see Kaynak/Setup/surucu/README.md)
powershell -ExecutionPolicy Bypass -File Kaynak\Paketle.ps1
```

Settings and the activity log are in `%LOCALAPPDATA%\NovaII_Isik_V2`.

## Third-party components

| Component | Use | License |
|---|---|---|
| [SDL3](https://github.com/libsdl-org/SDL) | Bluetooth and gamepad input (embedded) | zlib |
| [ViGEmClient](https://github.com/nefarius/ViGEmClient) | Talks to ViGEmBus (embedded) | MIT |
| [ViGEmBus](https://github.com/nefarius/ViGEmBus) | Virtual Xbox 360 controller driver (bundled in the setup) | BSD-3-Clause |
| [HidHide](https://github.com/nefarius/HidHide) | Hides the physical controller (bundled in the setup) | MIT |

NOVA Control itself is released under the [MIT License](LICENSE).

---

## Türkçe

**Fantech Nova II (WGP16) oyun kolu için Windows uygulaması: DS4Windows gibi, ama tek uygulama ve ekstra adım yok.**
Kolu USB ya da Bluetooth ile bağla; oyunlar onu tek bir Xbox 360 kolu olarak görür.

> Bağımsız, resmî olmayan bir projedir. Fantech ile bir ilişkisi yoktur.

![Işık sayfası](docs/lighting-en.png)

▶ [Tanıtım videosunu YouTube'da izle](https://youtu.be/bCLAExCrnuc)

### Özellikler

- **Otomatik Xbox 360 çıkışı.** Nova II (PS4 modu) USB ya da Bluetooth ile bağlanınca sanal Xbox 360 koluna dönüşür. Uygulama Windows ile birlikte açılır.
- **Oyunlarda tek kol.** Gerçek kol HidHide ile oyunlardan gizlenir, oyunlar kolu iki kez görmez. Uygulamadan çıkınca kol yeniden görünür.
- **Işık çubuğu.** Renk paleti ve parlaklık. Kol yeniden bağlanınca kendiliğinden uygulanır.
- **Titreşim.** Oyundaki titreşim USB ve Bluetooth'ta Nova II'ye iletilir, üç güç seviyesi var.
- **Profiller.** Analog ölü bölgeleri, tepki eğrisi, tetik başlangıcı ve tuş atama.
- **Bildirimler.** Bağlanma ve bağlantı kopma bildirimleri.
- **Türkçe / English** arayüz.

### İndirme ve kurulum

1. [Releases](https://github.com/talat-pasa/fantech-nova2-control/releases/latest) sayfasından `NovaControl-Setup-x.y.exe` dosyasını indir.
2. Çalıştır. Bilgisayarda yoksa gereken iki sürücüyü de kurar: ViGEmBus (sanal Xbox 360 kolu) ve HidHide (gerçek kolu gizleme). HidHide yeni kurulduysa bir kez yeniden başlat.
3. Nova II'yi **PS4 moduna** al, USB ile bağla ya da Windows Bluetooth ayarlarında eşleştir.

İlk seferde gerçek kolu oyunlardan gizlemek için bir kez yönetici izni sorulur, sonra bir daha sorulmaz.

Setup dijital olarak imzalı değil. Windows "bilinmeyen yayımcı" uyarısı gösterirse **Ek bilgi → Yine de çalıştır** de.

Taşınabilir zip de var; onu kullanırsan ViGEmBus'ı kendin kurmalısın ve gerçek kol oyunlardan **gizlenmez**. Gizleme adımı zamanlanmış görev üzerinden yönetici yetkisiyle çalıştığı için güvenlik nedeniyle yalnızca Program Files'a kurulan sürümde açıktır (herkesin yazabildiği bir klasördeki exe'yi başka bir program değiştirip UAC'yi atlatabilirdi).

**Gereksinim:** Windows 10 veya 11, 64 bit.

### Bilinen sınırlar

- Arkadaki iki tuş bilgisayara veri göndermez; onları kolun kendisinde programla.
- Kol gerçek pil seviyesi bildirmez, bu yüzden uygulama pil yüzdesi gösteremez.
