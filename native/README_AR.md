# KOKI Native 2.1 — Windows x64

نسخة KOKI الأصلية المطورة بـ C# وWPF و.NET 10. تم إيقاف مسار Python القديم.

## ميزات النسخة 2.1 preview
- واجهة WPF بهوية KOKI، مع ثيم داكن وفاتح وألوان برتقالي/أزرق/بنفسجي/أخضر محفوظة محليًا.
- تسجيل دخول Microsoft الرسمي مع حفظ الحسابات في ملف حسابات محلي مخصص داخل AppData، وإمكانية اختيار حساب محفوظ.
- جلب اسم اللاعب وUUID والسكن من Minecraft Services بعد تسجيل الدخول، وعرض جسم الشخصية في الشاشة الرئيسية عبر Crafatar.
- لا يوجد وضع مكرك أو تجاوز لترخيص Minecraft؛ تسجيل الدخول الرسمي مطلوب لتشغيل اللعبة في هذا الإصدار.
- قائمة إصدارات Minecraft الرسمية، Vanilla وFabric، تثبيت وإصلاح وتشغيل، وتحكم RAM.
- ملفات لعب منفصلة؛ حذف مدخل الملف الشخصي لا يحذف مجلد اللعبة أو العوالم.
- مكتبة Modrinth بصور المودات، الأسماء، الوصف، الناشر وعدد التنزيلات.
- فلاتر: مودات Fabric، Shaders، Resource Packs.
- تنزيل الملفات من CDN الرسمي لـ Modrinth مع التحقق من SHA-512 قبل التثبيت.
- تثبيت المودات في `mods`، الشيدرز في `shaderpacks`، وحزم الموارد في `resourcepacks`.
- سجل تشخيص وفتح مجلدات اللعبة والملفات المثبتة.

## التقنية
C# / WPF / .NET 10، CmlLib.Core 4.0.4، CmlLib.Core.Auth.Microsoft 3.5.2، Modrinth API v2.

## البناء
GitHub Actions يبني نسخة Windows x64 ذاتية الاحتواء عبر:
```powershell
dotnet restore .\native\KOKI.Launcher\KOKI.Launcher.csproj
dotnet build .\native\KOKI.Launcher\KOKI.Launcher.csproj -c Release
dotnet publish .\native\KOKI.Launcher\KOKI.Launcher.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

## ملاحظات الاختبار
نجاح البناء يثبت ترجمة الكود وإنشاء الحزمة فقط. يجب تجربة تسجيل دخول Microsoft، عرض السكن، تشغيل Vanilla/Fabric، البحث وتثبيت كل نوع من Modrinth على Windows فعلي قبل الإعلان عن النسخة بأنها مستقرة. توافق Minecraft 1.21.11 يحتاج تحقق تشغيل واقعي.

## الأمان والتوزيع
- حسابات Microsoft الرسمية فقط. كلمة المرور لا تُطلب داخل KOKI؛ استخدم نافذة Microsoft الرسمية.
- هذه حزمة تطوير غير موقّعة وليست جاهزة للتوزيع العام.
- لا تعطّل Smart App Control أو Windows Defender.
- لا توزّع نسخة GitHub Actions الداخلية؛ زر تنزيل الموقع يبقى مغلقًا حتى اختبار التثبيت وتوفير توزيع موثوق.
