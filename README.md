# KOKI CLIENT — الموقع

صفحة إطلاق ثابتة لمشروع KOKI CLIENT، بالعربية والإنجليزية، ومهيأة للنشر على GitHub Pages.

## الإصدار الحالي
- الإصدار الجديد: **1.7.1 Windows Fix**.
- حالة التنزيل: قيد الرفع؛ لن يتفعّل زر التحميل قبل وجود الملف داخل المستودع.
- الحزمة: `KOKI-Client-1.7.1-Windows-FIX.zip` — Windows x64 فقط.
- بصمة SHA-256:
`f9add92d028ea84ee5f6ea1904c56380bd92f4594e5ddaa8feef0ad7e772b1e0`

## رفع حزمة Windows
1. افتح مجلد [downloads](https://github.com/chakib5113-coder/kokiclient/tree/main/downloads).
2. اضغط **Add file** ثم **Upload files**.
3. ارفع `KOKI-Client-1.7.1-Windows-FIX.zip` واضغط **Commit changes**.
4. بعد التحقق من وجود الملف، غيّر حالة الإصدار في `downloads.json` إلى `released`.

## تفعيل الموقع على GitHub Pages
النشر يتم تلقائياً عبر GitHub Actions عند تحديث فرع `main`.
العنوان:
https://chakib5113-coder.github.io/kokiclient/

## التثبيت
1. فك ضغط ZIP بالكامل إلى مجلد عادي.
2. شغّل `KOKI-CLIENT-SETUP.bat`.
3. اترك نافذة المثبّت مفتوحة حتى تظهر رسالة النجاح ويفتح KOKI.
4. المتطلبات: Windows 10 x64 إصدار 1809 أو أحدث، أو Windows 11 x64. يستخدم هذا الإصدار Python 3.13 x64 ويثبتها عبر WinGet عند الحاجة.
5. يحتاج التثبيت الأول إلى اتصال إنترنت.

الحزمة ZIP وليست ملف EXE مستقلاً. لا تحذف مجلد بيانات المستخدم `%APPDATA%\\KOKI Launcher` لأنه يحتوي ملفات اللاعب والعوالم والإعدادات.

## الخصوصية والحماية
- الصفحة ثابتة ولا تحتوي تسجيل دخول أو قاعدة بيانات أو نموذج كلمات مرور.
- لا تدخل كلمة مرور Microsoft في نافذة غير موثوقة.
- لا تضع مفاتيح API أو أسراراً داخل هذا المستودع العام.
- حزم macOS وLinux غير منشورة حالياً.
