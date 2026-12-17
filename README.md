# KOKI CLIENT

الموقع الرسمي: https://chakib5113-coder.github.io/kokiclient/

## حالة المشروع
KOKI يجري تطويره كتطبيق Windows أصلي باستخدام C# وWPF و.NET 10. تم سحب حزم Python القديمة. زر التنزيل العام معطّل حتى اكتمال اختبار Windows الفعلي وتوفير توزيع موثوق.

## KOKI Native
المصدر: [native/KOKI.Launcher](native/KOKI.Launcher)

الميزات الحالية في النموذج:
- تسجيل الدخول بحساب Microsoft.
- Vanilla وFabric.
- ملفات لعب منفصلة مع حفظ إصدار اللعبة وRAM.
- اختيار إصدارات Minecraft وتثبيتها وإصلاح ملفاتها وتشغيلها.
- مكتبة Modrinth لمودات Fabric، مع التحقق من SHA-512.
- حذف ملف شخصي دون حذف العوالم أو مجلد اللعبة.
- سجل تشخيص.

## بناء Windows
آخر بناء Windows x64 الناجح: [GitHub Actions](https://github.com/chakib5113-coder/kokiclient/actions/runs/50048804498).

Artifact الاختبار الداخلي غير موقّع، وليس نسخة عامة. تسجيل الدخول وتشغيل Minecraft وتنزيل المودات تحتاج اختبارًا يدويًا على Windows قبل النشر.

راجع [دليل التطوير العربي](native/README_AR.md).
