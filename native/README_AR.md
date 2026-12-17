# KOKI Native — إعادة بناء اللانشر

هذا هو مشروع إعادة بناء KOKI كتطبيق Windows أصلي. لا يعتمد هذا المسار على Python أو ملفات BAT/PowerShell لتثبيت التطبيق.

## التقنية
- C# وWPF لواجهة Windows أصلية.
- .NET 10 LTS.
- CmlLib.Core لمحرك Minecraft.
- CmlLib.Core.Auth.Microsoft لتسجيل الدخول بحساب Microsoft.
- Windows x64 في هذه المرحلة.

## الحالة الحالية
هذا نموذج أولي داخلي وليس إصدارًا عامًا. يحتوي المشروع على واجهة WPF وتدفق تسجيل دخول Microsoft ومحاولة تثبيت وتشغيل Minecraft Vanilla 1.21.11. يجب اختبار التوافق الفعلي للإصدار 1.21.11 على Windows قبل الإطلاق. مدير المودات والملفات الشخصية ومركز الأداء ستُنقل بعد تثبيت أساس التشغيل.

مكتبة CmlLib تعلن دعم Vanilla وFabric وForge، لكن وثائقها العامة الحالية لا توثق اختبارًا صريحًا لـ Minecraft 1.21.11؛ لذلك لا نفترض التوافق قبل اختبار التشغيل على Windows.

## بناء المشروع على Windows
المطلوب:
- Windows 11 x64.
- .NET 10 SDK.
- Visual Studio 2022 مع حزمة تطوير تطبيقات .NET Desktop أو Visual Studio Code مع C# Dev Kit.

من مجلد المستودع:

~~~powershell
dotnet restore .\native\KOKI.Launcher\KOKI.Launcher.csproj
dotnet build .\native\KOKI.Launcher\KOKI.Launcher.csproj -c Release
~~~

نشر نسخة اختبار ذاتية الاحتواء (غير موقعة، للاختبار الداخلي فقط):

~~~powershell
dotnet publish .\native\KOKI.Launcher\KOKI.Launcher.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
~~~

## الأمان والتوزيع
- لا توزّع ملفات EXE/MSIX غير الموقعة على الجمهور ولا تطلب تعطيل Smart App Control.
- تنزيل GitHub Actions التجريبي مخصص لفحص البناء فقط، ولا يعد مثبتًا عامًا.
- مسار التوزيع المخطط هو حزمة MSIX تُرفع إلى Microsoft Store؛ توقيع Microsoft يحدث بعد قبول التطبيق في المتجر.
- يجب أن يتولى ولي الأمر أو المسؤول القانوني حساب النشر والتحقق من الهوية. لا ترفع وثائق هوية أو أسرارًا إلى GitHub.

## البيانات
تُحفظ بيانات اللعبة في مجلد KOKI Launcher داخل AppData، وسجل التشغيل في مجلد logs.
