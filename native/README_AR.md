# KOKI Native 3.1 — Windows x64

نسخة KOKI الأصلية المطورة بـ C# وWPF و.NET 10. تم إيقاف مسار Python القديم.

## إعادة تصميم الواجهة 3.1
- واجهة تنقّل جانبية مستوحاة من تنظيم اللانشرات الحديثة، مع شعار كوكي KOKI الأصلي فقط.
- صفحات مستقلة: Play وProfiles وExplore وChat وLooks وServers وStore وSettings.
- صفحة Play تعرض معاينة شخصية 3D وخيارات الملف والإصدار ومحرك التشغيل وزري اللعب والتثبيت.
- صفحة Profiles تعرض ملفات اللعب كبطاقات قابلة للبحث والفتح وإدارة المجلد والحذف.
- صفحة Looks تعرض نفس سكن Minecraft في عارض ثلاثي الأبعاد؛ السحب بالزر الأيسر للتدوير وعجلة الفأرة للتقريب.
- صفحة Servers تحفظ أسماء وعناوين السيرفرات محليًا، وتسمح بنسخ العنوان أو حذفه. لا تتصل بالسيرفر تلقائيًا.
- صفحة Chat وصفحة Store واجهتان تمهيديتان فقط، ولا تحتويان على دردشة أو مشتريات فعلية.
- CurseForge يفتح موقعه الخارجي فقط؛ تكامل API والتثبيت المباشر غير مفعّلين.
- Data Packs وModpacks قيد التطوير ولم يتم تفعيل تنزيلها أو استيرادها.

## ميزات Minecraft
- تسجيل دخول Microsoft الرسمي مع حفظ الحسابات واستخدام الحساب المحفوظ.
- لا يوجد وضع مكرك أو تجاوز لترخيص Minecraft؛ تسجيل الدخول الرسمي مطلوب لتشغيل اللعبة.
- قائمة إصدارات Minecraft الرسمية، Vanilla وFabric، تثبيت وإصلاح وتشغيل.
- ملفات لعب منفصلة؛ حذف بطاقة الملف لا يحذف مجلد اللعبة أو العوالم.
- التحكم بذاكرة RAM مع توصية وحد آمن بحسب الذاكرة المكتشفة.
- مكتبة Modrinth للمودات المتوافقة مع Fabric، وShaders، وحزم الموارد.
- تنزيل الملفات من CDN الرسمي لـ Modrinth مع التحقق من SHA-512 قبل التثبيت.
- مدير مودات محلية: عرض ملفات JAR وتفعيلها وتعطيلها وإزالتها من مجلد الملف الحالي.
- حزمة أداء Fabric اختيارية تحاول تثبيت إصدارات متوافقة من Fabric API وSodium وLithium وFerriteCore وEntity Culling وImmediatelyFast.
- فحص تشخيصي لمساحة القرص والذاكرة ومسار ملف اللعب وسجل التشغيل.

## التقنية
C# / WPF / .NET 10، CmlLib.Core 4.0.4، CmlLib.Core.Auth.Microsoft 3.5.2، Modrinth API v2، WPF 3D.

## البناء
GitHub Actions يبني نسخة Windows x64 ذاتية الاحتواء عبر:
```powershell
dotnet restore .\native\KOKI.Launcher\KOKI.Launcher.csproj
dotnet build .\native\KOKI.Launcher\KOKI.Launcher.csproj -c Release
dotnet publish .\native\KOKI.Launcher\KOKI.Launcher.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

## حالة الاختبار
نجاح البناء يثبت ترجمة الكود وإنشاء الحزمة فقط. يجب تجربة تسجيل دخول Microsoft، عرض السكن، تشغيل Vanilla/Fabric، البحث وتثبيت Modrinth، مدير المودات، وتخزين السيرفرات على Windows فعلي قبل إعلان النسخة مستقرة. لم يتم إجراء اختبار FPS تنافسي أو مقارنة أداء مع Lunar/FastClient.

## الأمان والتوزيع
- حسابات Microsoft الرسمية فقط. كلمة المرور لا تُطلب داخل KOKI؛ استخدم نافذة Microsoft الرسمية.
- هذه حزمة تطوير غير موقّعة وليست جاهزة للتوزيع العام.
- لا تعطّل Smart App Control أو Windows Defender.
- لا توزّع نسخة GitHub Actions الداخلية؛ زر تنزيل الموقع يبقى مغلقًا حتى اختبار التثبيت وتوفير توزيع موثوق.
