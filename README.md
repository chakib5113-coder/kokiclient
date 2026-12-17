# KOKI CLIENT — الموقع

صفحة إطلاق ثابتة لمشروع KOKI CLIENT، بالعربية والإنجليزية، ومهيأة للنشر على GitHub Pages.

## الملفات
- `index.html` — الموقع والتصميم والسلوك.
- `assets/koki-cookie.svg` — شعار KOKI.
- `downloads.json` — بيانات إصدار Windows 1.7.0 وحالة رابط التنزيل.
- `downloads/` — مكان حزم التنزيل الرسمية.

## تفعيل الموقع على GitHub Pages
1. افتح [إعدادات Pages](https://github.com/chakib5113-coder/kokiclient/settings/pages).
2. من **Build and deployment** اختر **Deploy from a branch**.
3. عند **Branch** اختر `main`، ثم المجلد `/(root)).
4. اضغط **Save**.
5. انتظر حتى يظهر عنوان الموقع في الصفحة نفسها.

العنوان المتوقع بعد التفعيل:
https://chakib5113-coder.github.io/kokiclient/

## رفع حزمة Windows
الحزمة الموجودة حالياً هي ZIP وليست EXE مستقلاً. لرفع الملف:
1. افتح مجلد [downloads](https://github.com/chakib5113-coder/kokiclient/tree/main/downloads).
2. اضغط **Add file** ثم **Upload files**.
3. ارفع `KOKI-Client-1.7.0-Windows-x64.zip` واضغط **Commit changes**.

بعد الرفع، افتح `downloads.json` وغيّر `status` من `preparing` إلى `released`، واجعل `url` يساوي:
`/kokiclient/downloads/KOKI-Client-1.7.0-Windows-x64.zip`

بصمة SHA-256 الحالية للحزمة:
`3fe75f6f3584f41ee618fae05ee6266810bc0b1ac903646334c6b7e4d9a53ba3`

لا تعدّل البصمة إلا إذا تغير ملف ZIP نفسه.

## تثبيت KOKI
فك الضغط إلى مجلد عادي، ثم شغّل `KOKI-CLIENT-SETUP.bat`. يتطلب ذلك Windows 10 x64 إصدار 1809 أو أحدث، أو Windows 11 x64. يلزم اتصال إنترنت عند أول تثبيت.

## الخصوصية والحماية
- الصفحة ثابتة ولا تحتوي تسجيل دخول أو قاعدة بيانات أو نموذج كلمات مرور.
- لا تدخل كلمة مرور Microsoft في نافذة غير موثوقة.
- لا تضع مفاتيح API أو أسراراً داخل هذا المستودع العام.
- حزم macOS وLinux غير منشورة حالياً.
