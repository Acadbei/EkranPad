# EkranPad

Ikki ekranli noutbuklar uchun **pastki sensorli ekranni to'liq klaviatura, touchpad va boshqaruv paneliga aylantiruvchi** Windows dasturi.
Intel N95 asosidagi ikki ekranli 14" noutbukda (2 × 2240×1400, Goodix GDIX1002 sensorlari) yaratilgan va sinalgan.

Dizayn: liquid glass + neumorfizm, [psymetra.uz](https://psymetra.uz) brend ranglarida (yalpiz `#E6F4F1`, feruza `#245C54`, oltin `#F0C85A`).

## Imkoniyatlar

- **To'liq klaviatura** — ekran kengligini to'liq egallaydi, F qatori (PrtSc, Ins, Del, Home, End, PgUp, PgDn), haqiqiy noutbukdagi kabi strelkalar, Windows logotipli Win tugmasi.
- **Tillar: EN / RU / UZ** — til almashganda tugmalardagi harflar ham almashadi; Windows'dagi joriy tilni o'zi kuzatadi.
- **Yangi o'zbek alifbosi** — `o`, `g`, `s`, `c` tugmalarini bosib tursangiz **ö, ğ, ş, ç** chiqadi; UZ rejimida `` ` `` = tutuq belgisi **ʼ**.
- **Touchpad** (12 × 7 sm): 1 barmoq — kursor, teging — chap tugma, 2 barmoq — aylantirish / o'ng tugma, 2 marta teging va suring — sudrash.
- **Tepada:** ekran yorqinligi slayderi, sekundlargacha soat va sana ("Noyabrning 18-kuni, Chorshanba").
- **Musiqa pleyeri** — Spotify, brauzer, Media Player va boshqalarda ijro etilayotgan qo'shiq nomi, albom rasmi, vaqt, boshqaruv tugmalari va tizim ovozi slayderi.
- **Tezkor tugmalar:** Bekor (Ctrl+Z), Nusxa (Ctrl+C), Hammasi (Ctrl+A), Qo'yish (Ctrl+V).
- **Bosish effekti** — tugma yonadi, ustida kattalashgan harf chiqadi; tegishda yumshoq chertish ovozi.
- **Ochish / yopish:** pastki ekranda **3 barmoq bilan 2 marta tegish**, **Ctrl+Alt+K**, tray belgisi yoki ish stolidagi "Klaviatura" yorlig'i.
- Klaviatura oynasi faol oynadan fokusni olmaydi — yozuv to'g'ridan-to'g'ri siz ishlayotgan dasturga tushadi.
- Windows bilan birga avtomatik ishga tushadi.

## O'rnatish

Qo'shimcha SDK kerak emas — Windows'dagi .NET Framework 4.x kompilyatori (`csc.exe`) ishlatiladi.

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Skript:
1. `EkranPad.cs` ni kompilyatsiya qiladi va ikonka (`EkranPad.ico`) yaratadi;
2. dasturni `%LOCALAPPDATA%\Programs\EkranPad` ga o'rnatadi;
3. ish stoliga "Klaviatura", "Sensorni sozlash" va "Sensorni asliga qaytarish" yorliqlarini qo'yadi;
4. dasturni ishga tushiradi.

Talablar: Windows 10/11 64-bit, ikkinchi (pastki) sensorli ekran.

## Sozlamalar

`%LOCALAPPDATA%\EkranPad\config.ini`:

| Kalit | Ma'nosi |
|---|---|
| `Speed` | touchpad kursor tezligi (standart `1.0`) |
| `ScreenWidthCm` | pastki ekran eni, sm (tugma o'lchami uchun) |
| `Sound` | tegishda chertish ovozi (`1`/`0`) |
| `Lang` | boshlang'ich til (`EN`/`RU`/`UZ`) |
| `TouchFix` | tajribaviy sensor tuzatuvchi (`0` — o'chiq, tavsiya etiladi) |

Ishlatilgan so'zlar va jurnal ham shu papkada saqlanadi.

## Fayllar

| Fayl | Vazifasi |
|---|---|
| `EkranPad.cs` | butun dastur (WinForms, Raw Input, SendInput, Core Audio, WMI, WinRT media) |
| `build.ps1` | kompilyatsiya, o'rnatish va yorliqlar |
| `TouchTest.cs` | sensor aniqligini o'lchash vositasi (nishonlarga tegish) |
| `sensor-rejim.ps1` | Windows tegishini yoqish/o'chirish (`TouchGate`) — tajribaviy tuzatuvchi uchun |

## Tajribaviy: sensor yo'nalishini tuzatish

Ba'zi ikki ekranli noutbuklarda umumiy Goodix drayveri panellardan birini teskari o'qiydi. `TouchFix=1` va `sensor-rejim.ps1 -Mode on` bilan EkranPad sensorlarni xom (Raw HID) o'qib, har bir ekranga alohida tuzatish qo'llaydi va tegishni sun'iy qalam (pen) sifatida qayta yuboradi. Bu rejim cheklangan (ko'p barmoqli imo-ishoralar yo'q), shuning uchun standart holatda o'chiq.

## Litsenziya

Shaxsiy foydalanish uchun.
