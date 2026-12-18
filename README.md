# youtube_block

Windows dasturi: **YouTube ni parol bilan bloklaydi.**

- O'rnatilishi bilan YouTube **barcha brauzerlarda** bloklanadi (Chrome, Edge, Firefox, Brave, Yandex, Opera va boshqalar).
- Parol avtomatik o'rnatiladi: `hechkim`. Uni dasturda "Parolni o'zgartirish" orqali almashtirish mumkin.
- Bloklashni **faqat parol bilan** o'chirish mumkin. 5 marta noto'g'ri kiritilsa — 30 soniya kutiladi.
- **+5 daqiqa**: parolsiz bosiladi, YouTube 5 daqiqaga ochiladi. Kuniga 4 marta, har kuni qaytadan 4 ta bo'ladi.
- Kompyuter qayta yonganda ham bloklash ishlayveradi.
- Kimdir hosts faylini yoki brauzer sozlamalarini qo'lda o'zgartirsa, bir necha soniyada bloklash qayta tiklanadi.

## O'rnatish

1. `YoutubeBlock.exe` ni yuklab oling (GitHub → **Actions** → oxirgi "EXE yig'ish" → `YoutubeBlock-exe`).
2. Uni oching. Windows "Kompyuteringiz himoyalandi" (SmartScreen) desa: **Batafsil** → **Baribir ishga tushirish**.
3. **O'rnatish va bloklash** tugmasini bosing va administrator ruxsatiga **Ha** deng.
4. Tayyor: YouTube bloklandi. Dastur `C:\Program Files\YoutubeBlock` ga o'rnatiladi, Ish stolida va Pusk menyusida
   "YouTube Block" yorlig'i paydo bo'ladi.

Dasturga .NET Framework 4.8 kerak — u Windows 10 va 11 da allaqachon bor.

## Qanday ishlaydi

- **hosts fayli** (`C:\Windows\System32\drivers\etc\hosts`): youtube.com, youtu.be va boshqa manzillar ochilmaydi.
- **Brauzer siyosatlari**: Chrome, Edge, Brave va Yandex da YouTube "taqiqlangan saytlar" ro'yxatiga qo'shiladi;
  barcha brauzerlarda (Firefox ham) DNS-over-HTTPS o'chiriladi (hosts ni chetlab o'tmaslik uchun). Siyosat o'zgarganda
  Windows'ga "guruh siyosati yangilandi" signali beriladi, shunda brauzerlar uni bir necha soniyada qayta o'qiydi.
  Firefox siyosatlarni faqat ishga tushganda o'qigani uchun unda YouTube ni hosts fayli bloklaydi. Shu sababli Chrome/Edge da
  "Tashkilotingiz tomonidan boshqariladi" yozuvi chiqadi — bu normal.
- **Windows xizmati** ("YouTube Block", SYSTEM huquqida): bloklashni ushlab turadi, oddiy foydalanuvchi uni to'xtata olmaydi.
- Bloklashni o'chirsangiz, hosts va siyosatlardagi faqat shu dastur qo'shgan qatorlar olib tashlanadi.

## O'chirib tashlash

Avval dasturda parol bilan bloklashni o'chiring, keyin **Dasturni o'chirib tashlash** havolasini bosing.
Bloklash yoqiq bo'lsa, o'chirib tashlashga ruxsat berilmaydi.

## Cheklovlar

- **Muhim:** kompyuterdan foydalanuvchi (masalan, bola) **administrator bo'lmagan oddiy akkauntda** ishlashi kerak.
  Administrator har qanday bloklovchi dasturni chetlab o'ta oladi (xizmatni to'xtatish, fayllarni o'chirish).
  Administrator parolini faqat siz biling.
- Brauzerlar ichidagi VPN/proksi kengaytmalari yoki ba'zi kam tarqalgan brauzerlar bloklashni chetlab o'tishi mumkin.
- "+5 daqiqa" tugaganda brauzerlarning ochiq ulanishlari uziladi (90 soniya davomida har 10 soniyada), shuning uchun
  ochiq turgan YouTube sahifasi ishlashdan to'xtaydi. Ammo videoning oldindan yuklangan qismi (odatda bir necha o'n soniya)
  oxirigacha o'ynashi mumkin. Shu paytda boshqa saytlar ham bir lahzaga qayta ulanadi, ochiq yuklab olishlar uzilishi mumkin.
- Ulanishlarni uzish IPv4 uchun ishlaydi (Windows IPv6 ulanishlarni uzishga imkon bermaydi).
- Chrome/Edge da QUIC o'chiriladi; bu sozlama kuchga kirishi uchun brauzerni bir marta to'liq yopib ochish kerak.

## Yig'ish

```bash
dotnet run --project tests/CoreTests      # testlar
dotnet build src/YoutubeBlock -c Release  # src/YoutubeBlock/bin/Release/net48/YoutubeBlock.exe
```
