# KOKI Native 2.0 — Windows x64

مشروع KOKI كتطبيق Windows أصلي باستخدام C# وWPF و.NET 10. لا يعتمد على Python أو ملفات BAT/PowerShell لتشغيل التطبيق.

## الميزات الموجودة في النموذج
- واجهة WPF أصلية بهوية KOKI البرتقالية والسوداء.
- تسجيل دخول Microsoft باستخدام CmlLib.Core.Auth.Microsoft.
- تحميل قائمة إصدارات Minecraft الرسمية (Release).
- تثبيت وإصلاح ملفات إصدار Minecraft المختار مع شريط تقدم.
- تشغيل Minecraft بعد تسجيل الدخول.
- اختيار RAM من 2 إلى 16 GB.
- ملفات لعب منفصلة؛ لكل ملف مجلد لعبة خاص وإصدار ومحرك وRAM محفوظة محليًا.
- اختيار Vanilla أو Fabric لكل ملف شخصي.
- مكتبة Modrinth داخل اللانشر للبحث عن مودات Fabric المتوافقة مع إصدار اللعبة.
- تنزيل ملف المود من CDN الرسمي لـ Modrinth والتحقق من SHA-512 قبل حفظه في مجلد mods.
- حذف ملف شخصي من القائمة دون حذف مجلد اللعبة أو العوالم أو المودات.
- سجل تشخيص محلي وفتح مجلدات اللعبة والسجلات من الواجهة.

## التقنية
- C# / WPF.
- .NET 10.
- CmlLib.Core 4.0.4.
- CmlLib.Core.Auth.Microsoft 3.5.2.
- Modrinth API v2.

## البناء والاختبارات الآلية
- GitHub Actions يبني نسخة Windows x64 ذاتية الاحتواء بنجاح.
- آخر بناء داخلي: [KOKI Native Windows Preview](https://github.com/chakib5113-coder/kokiclient/actions/runs/50048804498).
- Artifact الناتج اسمه `KOKI-Native-Windows-x64-INTERNAL-UNSIGNED`.
- ملف EXE ذاتي الاحتواء داخل أرشيف الاختبار، وحجمه نحو 75.9 MB.

## ما لم يتم اختباره بعد
نجاح البناء لا يساوي نجاح التشغيل على جهاز لاعب. لم يتم حتى الآن تنفيذ اختبار يدوي على Windows لحساب Microsoft، وتنزيل Minecraft، وتشغيل Vanilla أو Fabric، أو اختبار تنزيل مود من Modrinth داخل اللعبة. توافق CmlLib مع Minecraft 1.21.11 يحتاج اختبارًا فعليًا قبل ادعاء دعمه الكامل.

## بيانات اللاعب
تُحفظ ملفات إعدادات KOKI في `%APPDATA%\KOKI Launcher`. لكل ملف شخصي مجلد مستقل تحت `Profiles\<profile-id>\game`. عند حذف الملف الشخصي من القائمة تبقى ملفات اللعبة والعوالم على القرص.

## البناء محليًا
المتطلبات: Windows x64 و.NET 10 SDK.

~~~powershell
dotnet restore .\native\KOKI.Launcher\KOKI.Launcher.csproj
dotnet build .\native\KOKI.Launcher\KOKI.Launcher.csproj -c Release
~~~

نشر نسخة داخلية للاختبار:

~~~powershell
dotnet publish .\native\KOKI.Launcher\KOKI.Launcher.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
~~~

## الأمان والتوزيع
- هذه النسخة **داخلية غير موقّعة** وليست للنشر العام.
- لا تطلب من المستخدمين تعطيل Smart App Control أو Windows Defender.
- زر التنزيل العام في الموقع سيبقى معطّلًا حتى اكتمال اختبار Windows الفعلي وتوفير توقيع/توزيع موثوق.
- مسار التوزيع المخطط هو MSIX عبر Microsoft Store بعد المراجعة. لا نعد بأن EXE غير موقّع سيتجاوز Smart App Control.
- لا تدخل كلمة مرور Microsoft في نافذة غير رسمية أو غير متوقعة.
