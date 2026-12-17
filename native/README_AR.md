# KOKI Native 2.0 — Windows x64

مشروع KOKI الجديد كتطبيق Windows أصلي باستخدام C# وWPF و.NET 10. لا يعتمد على Python أو ملفات BAT/PowerShell لتشغيل التطبيق.

## ما يعمل في النموذج الحالي
- واجهة WPF أصلية بهوية KOKI البرتقالية والسوداء.
- تسجيل دخول Microsoft باستخدام CmlLib.Core.Auth.Microsoft.
- تحميل قائمة إصدارات Minecraft الرسمية (Release).
- تثبيت أو إصلاح ملفات إصدار Minecraft المختار مع شريط تقدم.
- تشغيل Minecraft بعد تسجيل الدخول.
- اختيار RAM: من 2 إلى 16 GB.
- ملفات لعب منفصلة، لكل ملف مجلد لعبة خاص وإصدار ومحرك وRAM محفوظة محليًا.
- Vanilla وFabric (يُثبّت أحدث Fabric Loader المتاح لإصدار Minecraft المختار).
- سجل تشخيص محلي وفتح مجلدات اللعبة والسجلات من الواجهة.
- حفظ بيانات اللاعبين في `%APPDATA%\KOKI Launcher`.

## التقنية
- C# / WPF.
- .NET 10.
- CmlLib.Core 4.0.4.
- CmlLib.Core.Auth.Microsoft 3.5.2.

## البناء والاختبارات
- GitHub Actions يبني نسخة Windows x64 ذاتية الاحتواء بنجاح.
- آخر بناء داخلي ناجح: [KOKI Native Windows Preview](https://github.com/chakib5113-coder/kokiclient/actions/runs/50046715196).
- ملف CI الناتج هو EXE ذاتي الاحتواء داخل Artifact باسم `KOKI-Native-Windows-x64-INTERNAL-UNSIGNED`.

**مهم:** البناء نجح، لكن لم يُختبر تسجيل الدخول أو تنزيل وتشغيل Minecraft على جهاز Windows فعلي حتى الآن. كما أن توافق CmlLib مع Minecraft 1.21.11 يحتاج اختبار تشغيل حقيقي؛ صفحة مشروع CmlLib تذكر أن الإصدارات المختبرة تصل إلى 1.21. لا نعلن دعم 1.21.11 نهائيًا قبل الاختبار.

## تسجيل الدخول
تدفق CmlLib الافتراضي على Windows يستخدم WebView2 لتسجيل دخول Microsoft؛ يتطلب وجود WebView2 Runtime. لا تدخل كلمة مرور Microsoft في أي نافذة غير رسمية أو غير متوقعة.

## الأمان والتوزيع
- هذه نسخة **داخلية غير موقّعة** وليست للتوزيع العام.
- لا تطلب من المستخدمين تعطيل Smart App Control أو Windows Defender.
- سيبقى زر التنزيل العام معطّلًا حتى اختبار التثبيت والتشغيل وتوفير توقيع/توزيع موثوق.
- المسار المخطط للتوزيع هو MSIX عبر Microsoft Store بعد مراجعة التطبيق. توقيع Microsoft Store للحزم المقبولة يوفّره المتجر.
- تسجيل حساب مطوّر فردي في Store أصبح بلا رسوم، لكنه يتطلب تحقق هوية حكومي؛ يجب أن يدير ذلك ولي الأمر أو صاحب الحساب القانوني.

## البناء محليًا
المتطلبات: Windows x64 و.NET 10 SDK.

~~~powershell
dotnet restore .\native\KOKI.Launcher\KOKI.Launcher.csproj
dotnet build .\native\KOKI.Launcher\KOKI.Launcher.csproj -c Release
~~~

نشر نسخة داخلية غير موقعة:
~~~powershell
dotnet publish .\native\KOKI.Launcher\KOKI.Launcher.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
~~~

لا تستخدم نسخة CI غير الموقعة كإصدار عام.
