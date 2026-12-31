// The feature's own translations, so the shared en.json / ar.json files stay untouched.
import i18n from '../../i18n/config';

const rows = {
  menu: ['WhatsApp assistant', 'مساعد واتساب'],
  subtitle: ['Let customers book by messaging your salon.', 'دع العملاء يحجزون بمراسلة صالونك.'],
  tabInbox: ['Conversations', 'المحادثات'], tabConnection: ['Connection', 'الربط'], tabAssistant: ['Assistant', 'المساعد'], tabStats: ['Statistics', 'الإحصائيات'],
  connected: ['Connected', 'متصل'], notConnected: ['Not connected', 'غير متصل'],
  number: ['Phone number', 'رقم الهاتف'], business: ['Business name', 'اسم النشاط'],
  connect: ['Connect WhatsApp Business', 'ربط واتساب للأعمال'], reconnect: ['Reconnect', 'إعادة الربط'], disconnect: ['Disconnect', 'فصل'],
  confirmDisconnect: ['Disconnect this number? The assistant will stop replying.', 'فصل هذا الرقم؟ سيتوقف المساعد عن الرد.'],
  pin: ['6-digit two-step PIN (only for a new number)', 'رمز التحقق بخطوتين من 6 أرقام (للرقم الجديد فقط)'],
  notSetUp: ['WhatsApp is not set up on this server yet. Ask your ZAYNA administrator to add the Meta app settings.', 'لم يتم إعداد واتساب على الخادم بعد. اطلب من مسؤول زينة إضافة إعدادات تطبيق ميتا.'],
  noAi: ['No AI provider is configured, so the assistant cannot be switched on.', 'لم يتم إعداد مزود ذكاء اصطناعي، لذا لا يمكن تشغيل المساعد.'],
  cancelled: ['The connection was not completed.', 'لم يكتمل الربط.'],
  connectFirst: ['Connect your WhatsApp number first.', 'اربط رقم واتساب أولاً.'],
  enabled: ['Reply to customers automatically', 'الرد على العملاء تلقائياً'],
  language: ['Reply language', 'لغة الرد'], auto: ['Match the customer', 'حسب لغة العميل'],
  instructions: ['Instructions for the assistant', 'تعليمات للمساعد'], info: ['Business information customers ask about', 'معلومات يسأل عنها العملاء'],
  allowBooking: ['Customers can book', 'يمكن للعملاء الحجز'], allowCancel: ['Customers can cancel', 'يمكن للعملاء الإلغاء'], allowReschedule: ['Customers can reschedule', 'يمكن للعملاء تغيير الموعد'],
  save: ['Save settings', 'حفظ الإعدادات'], saved: ['Settings saved', 'تم حفظ الإعدادات'],
  all: ['All', 'الكل'], waiting: ['Waiting for staff', 'بانتظار الموظف'],
  empty: ['No conversations yet. They appear when customers message your number.', 'لا توجد محادثات بعد. ستظهر عندما يراسل العملاء رقمك.'],
  pick: ['Choose a conversation.', 'اختر محادثة.'], unknown: ['WhatsApp customer', 'عميل واتساب'], back: ['Back', 'رجوع'],
  takeOver: ['Take over', 'تولَّ المحادثة'], release: ['Return to assistant', 'إعادة للمساعد'],
  you: ['Staff', 'الموظف'], bot: ['Assistant', 'المساعد'],
  write: ['Write a reply', 'اكتب رداً'], send: ['Send', 'إرسال'],
  closed: ['The customer last wrote over 24 hours ago, so WhatsApp does not allow a free-form reply.', 'مضى أكثر من 24 ساعة على آخر رسالة من العميل، لذا لا يسمح واتساب بالرد الحر.'],
  older: ['More', 'المزيد'], retry: ['Could not load. Try again', 'تعذر التحميل. حاول مرة أخرى'],
  s1: ['Sent', 'أُرسلت'], s2: ['Sent', 'أُرسلت'], s3: ['Delivered', 'وصلت'], s4: ['Read', 'قُرئت'], s5: ['Not sent', 'لم تُرسل'],
  days: ['Last 30 days', 'آخر 30 يوماً'],
  activeConversations: ['Active conversations', 'المحادثات النشطة'], waitingForStaff: ['Waiting for staff now', 'بانتظار الموظف الآن'],
  received: ['Messages received', 'الرسائل الواردة'], sentByAssistant: ['Assistant replies', 'ردود المساعد'], sentByStaff: ['Staff replies', 'ردود الموظفين'], bookingsCreated: ['Bookings made', 'الحجوزات المنجزة'],
};

['en', 'ar'].forEach((lng, i) => i18n.addResourceBundle(lng, 'translation',
  { whatsapp: Object.fromEntries(Object.entries(rows).map(([k, v]) => [k, v[i]])) }, true, true));
