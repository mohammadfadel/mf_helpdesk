import { mkdirSync, writeFileSync } from 'node:fs'
import { dirname, join } from 'node:path'
import { fileURLToPath } from 'node:url'

const root = dirname(fileURLToPath(import.meta.url))
const htmlDir = join(root, 'html')
const logo = 'file:///D:/cursor/Help%20Desk/logo.png'
mkdirSync(htmlDir, { recursive: true })

const css = `
  @page { size: A4; margin: 16mm 16mm 18mm; }
  * { box-sizing: border-box; }
  body { margin: 0; color: #122033; font-family: "Segoe UI", Tahoma, sans-serif; font-size: 11pt; line-height: 1.55; }
  html[dir="rtl"] body { line-height: 1.85; }
  img.logo { height: 52px; width: auto; }
  .cover { border-bottom: 3px solid #0f766e; padding-bottom: 14px; margin-bottom: 18px; }
  .kicker { margin: 10px 0 0; color: #0f766e; font-weight: 700; letter-spacing: .04em; text-transform: uppercase; font-size: 10pt; }
  h1 { margin: 4px 0 0; font-size: 22pt; line-height: 1.25; }
  .role { margin: 6px 0 0; font-size: 14pt; font-weight: 650; }
  .meta { margin: 6px 0 0; color: #526277; font-size: 10pt; }
  h2 { margin: 18px 0 6px; font-size: 14pt; color: #0e1c2f; break-after: avoid; }
  h3 { margin: 12px 0 4px; font-size: 12pt; break-after: avoid; }
  p { margin: 0 0 8px; }
  ul, ol { margin: 0 0 10px; padding-inline-start: 20px; }
  li { margin: 0 0 4px; }
  table { width: 100%; border-collapse: collapse; margin: 8px 0 12px; font-size: 10pt; break-inside: avoid; }
  th, td { border: 1px solid #d5deea; padding: 6px 8px; text-align: start; vertical-align: top; }
  th { background: #eef6f5; }
  .note, .warn { border-radius: 8px; padding: 8px 12px; margin: 8px 0 12px; break-inside: avoid; }
  .note { background: #f3f8f7; border: 1px solid #c9e4df; }
  .warn { background: #fff7ed; border: 1px solid #fed7aa; }
  .foot { margin-top: 18px; color: #64748b; font-size: 9pt; }
`

function page({ lang, dir, title, role, body }) {
  return `<!doctype html>
<html lang="${lang}" dir="${dir}">
<head>
  <meta charset="utf-8" />
  <title>${title}</title>
  <style>${css}</style>
</head>
<body>
  <header class="cover">
    <img class="logo" src="${logo}" alt="Bee Informatic Technology" />
    <p class="kicker">HIS Support</p>
    <h1>${title}</h1>
    <p class="role">${role}</p>
    <p class="meta">Bee Informatic Technology · October 2026</p>
  </header>
  ${body}
  <p class="foot">${dir === 'rtl' ? 'دليل استخدام بوابة دعم نظام المعلومات الصحية. لا يُرفق بهذا الدليل أي بيانات مرضى.' : 'User guide for the HIS Support portal. This guide contains no patient data.'}</p>
</body>
</html>`
}

function block(parts) {
  return parts.filter(Boolean).join('\n')
}

const sharedEn = {
  signIn: `
    <h2>Sign in and find your way</h2>
    <ol>
      <li>Open the HIS Support portal in your browser. On this computer the local address is <strong>http://localhost:5173</strong>.</li>
      <li>Enter your work email and password, then choose <strong>Sign in</strong>.</li>
      <li>Use the panel icon at the left of the search bar to show or hide the menu (Dashboard, tickets, and the rest of your list).</li>
      <li>Use <strong>عربي</strong> or <strong>EN</strong> to switch language. Arabic uses a right-to-left layout.</li>
      <li>The bell opens notifications. Search finds tickets by reference, subject, organization, requester, or agent.</li>
      <li>Open <strong>My profile</strong> to change your name, phone, language, or password. A password needs at least 10 characters, with an uppercase letter, a lowercase letter, and a digit.</li>
    </ol>
    <div class="warn"><strong>Patient privacy.</strong> Do not type or attach patient-identifiable information, passwords, or access tokens. Use redacted screenshots and sanitized logs. Allowed files are images, PDF, text, and zip, up to 10 MB each.</div>`,
  practice: `
    <h2>Local practice account</h2>
    <p>These accounts exist only when demonstration data is enabled. The shared password is <strong>HelpDesk!2026</strong>. Do not reuse it outside this local portal.</p>`,
}

const sharedAr = {
  signIn: `
    <h2>تسجيل الدخول والتنقل</h2>
    <ol>
      <li>افتح بوابة دعم نظام المعلومات الصحية في المتصفح. على هذا الجهاز العنوان المحلي هو <strong>http://localhost:5173</strong>.</li>
      <li>أدخل بريد العمل وكلمة المرور، ثم اختر <strong>دخول</strong>.</li>
      <li>استخدم أيقونة اللوحة بجانب البحث لإظهار قائمة النظام أو إخفائها (لوحة المعلومات والتذاكر وبقية العناصر).</li>
      <li>استخدم <strong>EN</strong> أو <strong>عربي</strong> لتبديل اللغة. العربية تعرض الواجهة من اليمين إلى اليسار.</li>
      <li>الجرس يفتح التنبيهات. البحث يجد التذاكر بالرقم أو الموضوع أو المنشأة أو مقدم الطلب أو موظف الدعم.</li>
      <li>من <strong>ملفي</strong> يمكن تغيير الاسم والهاتف واللغة وكلمة المرور. كلمة المرور 10 أحرف على الأقل، وفيها حرف كبير وحرف صغير ورقم.</li>
    </ol>
    <div class="warn"><strong>خصوصية المرضى.</strong> لا تكتب ولا ترفق معلومات تُعرّف بالمريض، ولا كلمات مرور، ولا رموز دخول. استخدم لقطات مخفية الهوية وسجلات منظفة. الملفات المسموحة هي الصور وPDF والنص وzip، بحد 10 ميغابايت للملف.</div>`,
  practice: `
    <h2>حساب التجربة المحلي</h2>
    <p>هذه الحسابات موجودة فقط عند تفعيل بيانات العرض. كلمة المرور المشتركة هي <strong>HelpDesk!2026</strong>. لا تستخدمها خارج هذه البوابة المحلية.</p>`,
}

const ticketFieldsEn = `
  <h3>What you enter</h3>
  <p>Your name and organization are taken from your account. You do not type them.</p>
  <ul>
    <li>Subject, type, HIS module, description, and business impact.</li>
    <li>Affected users and departments.</li>
    <li>Environment: Production, Testing, or Development. The HIS version is suggested from your organization's environment.</li>
    <li>Steps to reproduce, expected result, actual result, and any error message.</li>
    <li>Screenshots or documents. Related knowledge articles appear while you type the subject.</li>
  </ul>
  <p>Types: Incident / Problem, Service request, Change request, Access or permission request, Integration issue, Data or reporting issue.</p>`

const ticketFieldsAr = `
  <h3>ما تدخله</h3>
  <p>الاسم والمنشأة يُؤخذان من حسابك. لا تكتبهما.</p>
  <ul>
    <li>الموضوع، والنوع، ووحدة النظام، والوصف، والأثر على العمل.</li>
    <li>عدد المستخدمين المتأثرين والأقسام.</li>
    <li>البيئة: الإنتاج أو الاختبار أو التطوير. يُقترح إصدار النظام من بيئة منشأتك.</li>
    <li>خطوات إعادة المشكلة، والنتيجة المتوقعة، والنتيجة الفعلية، ورسالة الخطأ إن وُجدت.</li>
    <li>لقطات الشاشة أو المستندات. تظهر مقالات معرفة ذات صلة أثناء كتابة الموضوع.</li>
  </ul>
  <p>الأنواع: عطل / مشكلة، طلب خدمة، طلب تغيير، طلب صلاحية، مشكلة تكامل، مشكلة بيانات أو تقارير.</p>`

const statusEn = `
  <table>
    <tr><th>Status</th><th>Meaning</th></tr>
    <tr><td>New</td><td>Submitted and not yet accepted.</td></tr>
    <tr><td>Open</td><td>Accepted by support.</td></tr>
    <tr><td>In progress</td><td>Support is working on it.</td></tr>
    <tr><td>Waiting for customer</td><td>Support needs more information from the hospital. The response clock pauses.</td></tr>
    <tr><td>Escalated</td><td>Raised for urgent attention.</td></tr>
    <tr><td>Resolved</td><td>Support recorded a resolution. The hospital can confirm, rate, or reopen.</td></tr>
    <tr><td>Closed</td><td>Finished. Reopen is still possible inside the configured window.</td></tr>
    <tr><td>Reopened</td><td>Returned to support after resolution or closure.</td></tr>
  </table>`

const statusAr = `
  <table>
    <tr><th>الحالة</th><th>المعنى</th></tr>
    <tr><td>جديدة</td><td>أُرسلت ولم تُقبل بعد.</td></tr>
    <tr><td>مفتوحة</td><td>قبلها فريق الدعم.</td></tr>
    <tr><td>قيد المعالجة</td><td>الدعم يعمل عليها.</td></tr>
    <tr><td>بانتظار العميل</td><td>الدعم يحتاج معلومات إضافية من المنشأة. يتوقف مؤقت حساب زمن الاستجابة.</td></tr>
    <tr><td>مصعّدة</td><td>رُفعت للاهتمام العاجل.</td></tr>
    <tr><td>تم الحل</td><td>سجّل الدعم الحل. يمكن للمنشأة التأكيد أو التقييم أو إعادة الفتح.</td></tr>
    <tr><td>مغلقة</td><td>اكتملت. تبقى إعادة الفتح ممكنة خلال المدة المحددة.</td></tr>
    <tr><td>أُعيد فتحها</td><td>عادت إلى الدعم بعد الحل أو الإغلاق.</td></tr>
  </table>`

const slaEn = `
  <p>Two clocks are shown on each ticket: <strong>Response SLA</strong> (time until the first public reply from the company) and <strong>Resolution SLA</strong> (time until the ticket is resolved). An internal note does not count as a response. Waiting for the hospital pauses both clocks. Badges say On track, Due soon, Overdue, Paused, or Met.</p>
  <p>Demonstration targets, which an administrator can change: Critical 15 minutes to respond and 4 hours to resolve, counted on the clock. High 1 hour / 8 hours, Medium 4 hours / 24 hours, and Low 8 hours / 40 hours, counted in business hours. The default calendar is Asia/Riyadh, Sunday to Thursday, 08:00–17:00. These are portal settings, not a contract.</p>`

const slaAr = `
  <p>تظهر ساعتان على كل تذكرة: <strong>زمن الاستجابة</strong> (حتى أول رد عام من الشركة) و<strong>زمن الحل</strong> (حتى تسجيل الحل). الملاحظة الداخلية لا تُعد رداً. حالة «بانتظار العميل» توقف الساعتين. الشارات: في المسار، قرب الاستحقاق، متأخر، متوقف مؤقتاً، أو مستوفى.</p>
  <p>أهداف العرض، ويمكن للمسؤول تغييرها: الحرجة 15 دقيقة للاستجابة و4 ساعات للحل بالوقت الفعلي. العالية ساعة / 8 ساعات، والمتوسطة 4 ساعات / 24 ساعة، والمنخفضة 8 ساعات / 40 ساعة، بساعات العمل. التقويم الافتراضي هو آسيا/الرياض، من الأحد إلى الخميس، 08:00–17:00. هذه إعدادات للبوابة وليست التزاماً تعاقدياً.</p>`

const guides = [
  {
    file: 'Hospital-IT-User',
    roleEn: 'Hospital IT User',
    roleAr: 'مستخدم تقنية المعلومات في المنشأة',
    titleEn: 'User guide',
    titleAr: 'دليل المستخدم',
    en: block([
      sharedEn.signIn,
      `<h2>Your menu</h2>
      <ul>
        <li><strong>Dashboard</strong> answers three questions: what is still open, what the company is working on, and which tickets need your reply.</li>
        <li><strong>Create ticket</strong> starts a new incident or request.</li>
        <li><strong>My tickets</strong> lists tickets you opened.</li>
        <li><strong>Organization tickets</strong> lists the tickets you are allowed to see in your hospital, clinic, or center.</li>
        <li><strong>Notifications</strong>, <strong>Knowledge base</strong>, and <strong>My profile</strong>.</li>
      </ul>
      <p>You only see your own organization. Another hospital's ticket, file, or user returns “not found”, even if you change the address.</p>`,
      `<h2>Read the dashboard</h2>
      <p>The cards count Total, New / open, In progress, Waiting for you, Resolved, and Critical or high. “Waiting for you” and the yellow list are tickets where support asked for more information. Open a card to filter the ticket list.</p>`,
      `<h2>Create a ticket</h2>
      <ol>
        <li>Choose <strong>Create ticket</strong>.</li>
        <li>Read the privacy warning, then complete the form.</li>
        <li>Search the knowledge base from the suggestions before you submit, if an article already solves the issue.</li>
        <li>Choose <strong>Submit</strong>. The portal assigns a reference such as <strong>HIS-2026-000123</strong> and shows the ticket.</li>
      </ol>
      ${ticketFieldsEn}`,
      `<h2>Follow the conversation</h2>
      <ol>
        <li>Open the ticket from the dashboard, a notification, or search.</li>
        <li>Read the original request, public replies, attachments, and the history of status and assignment changes.</li>
        <li>Write in <strong>Public reply</strong> and choose <strong>Send reply</strong>. You can attach another file.</li>
        <li>If the ticket is Waiting for customer, your reply returns it to Open so support can continue.</li>
      </ol>
      <div class="note">You never see <strong>Internal note</strong>. Those notes stay with the software company, in the screen and in the service that loads the ticket.</div>`,
      `<h2>Confirm, rate, or reopen</h2>
      <ol>
        <li>When the status is Resolved, read the resolution and root cause.</li>
        <li>Choose <strong>Rate support</strong> (1 to 5) if you want to leave a score.</li>
        <li>Choose <strong>Close</strong> when the result is acceptable.</li>
        <li>Choose <strong>Reopen</strong> if the issue returned. The default window is 7 days after resolution or closure, unless an administrator changed it.</li>
      </ol>
      <h2>Statuses you will see</h2>
      ${statusEn}
      <h2>What the SLA badges mean</h2>
      ${slaEn}
      <h2>What this role cannot do</h2>
      <ul>
        <li>Open another organization's tickets, attachments, users, or reports.</li>
        <li>Read internal notes or assign company staff.</li>
        <li>Change priority, escalate, or record the company resolution.</li>
        <li>Create users or change portal settings.</li>
      </ul>`,
      sharedEn.practice + `<p>Example: <strong>noura.ali@cityhospital.local</strong> at City General Hospital. This account prefers Arabic.</p>`,
    ]),
    ar: block([
      sharedAr.signIn,
      `<h2>قائمتك</h2>
      <ul>
        <li><strong>لوحة المعلومات</strong> تجيب عن ثلاثة أسئلة: ما الذي ما زال مفتوحاً، وماذا تعالج الشركة، وما الذي يحتاج ردكم.</li>
        <li><strong>تذكرة جديدة</strong> تبدأ عطلاً أو طلباً.</li>
        <li><strong>تذاكري</strong> تعرض التذاكر التي فتحتها.</li>
        <li><strong>تذاكر المنشأة</strong> تعرض تذاكر مستشفاك أو عيادتك أو مركزك المسموح لك برؤيتها.</li>
        <li><strong>التنبيهات</strong> و<strong>قاعدة المعرفة</strong> و<strong>ملفي</strong>.</li>
      </ul>
      <p>ترى منشأتك فقط. تذكرة منشأة أخرى أو ملفها أو مستخدموها تظهر كأنها غير موجودة، حتى إذا غيّرت العنوان.</p>`,
      `<h2>قراءة لوحة المعلومات</h2>
      <p>البطاقات تحسب: كل التذاكر، جديدة / مفتوحة، قيد المعالجة، بانتظاركم، تم حلها، وحرجة أو عالية. «بانتظاركم» والقائمة الصفراء هي التذاكر التي طلب الدعم عنها معلومات إضافية. افتح البطاقة لتصفية القائمة.</p>`,
      `<h2>إنشاء تذكرة</h2>
      <ol>
        <li>اختر <strong>تذكرة جديدة</strong>.</li>
        <li>اقرأ تنبيه الخصوصية، ثم أكمل النموذج.</li>
        <li>راجع اقتراحات قاعدة المعرفة قبل الإرسال إذا كان مقال يحل المشكلة.</li>
        <li>اختر <strong>إرسال</strong>. تعطي البوابة رقماً مثل <strong>HIS-2026-000123</strong> وتعرض التذكرة.</li>
      </ol>
      ${ticketFieldsAr}`,
      `<h2>متابعة المحادثة</h2>
      <ol>
        <li>افتح التذكرة من اللوحة أو من تنبيه أو من البحث.</li>
        <li>اقرأ الطلب الأصلي والردود العامة والمرفقات وسجل الحالة والإسناد.</li>
        <li>اكتب في <strong>رد عام</strong> ثم <strong>إرسال الرد</strong>. يمكن إرفاق ملف آخر.</li>
        <li>إذا كانت الحالة «بانتظار العميل»، يعيد ردك التذكرة إلى «مفتوحة» ليتابع الدعم.</li>
      </ol>
      <div class="note">لا ترى <strong>ملاحظة داخلية</strong>. تبقى هذه الملاحظات لدى الشركة، في الشاشة وفي الخدمة التي تجلب التذكرة.</div>`,
      `<h2>التأكيد أو التقييم أو إعادة الفتح</h2>
      <ol>
        <li>عندما تصبح الحالة «تم الحل»، اقرأ الحل والسبب الجذري.</li>
        <li>اختر <strong>تقييم الدعم</strong> من 1 إلى 5 إذا أردت تسجيل درجة.</li>
        <li>اختر <strong>إغلاق</strong> عندما تكون النتيجة مقبولة.</li>
        <li>اختر <strong>إعادة فتح</strong> إذا عاد العطل. المدة الافتراضية 7 أيام بعد الحل أو الإغلاق، ما لم يغيّرها المسؤول.</li>
      </ol>
      <h2>الحالات التي تراها</h2>
      ${statusAr}
      <h2>معنى شارات مستوى الخدمة</h2>
      ${slaAr}
      <h2>ما لا يستطيع هذا الدور فعله</h2>
      <ul>
        <li>فتح تذاكر منشأة أخرى أو ملفاتها أو مستخدميها أو تقاريرها.</li>
        <li>قراءة الملاحظات الداخلية أو إسناد موظفي الشركة.</li>
        <li>تغيير الأولوية أو التصعيد أو تسجيل حل الشركة.</li>
        <li>إنشاء مستخدمين أو تغيير إعدادات البوابة.</li>
      </ul>`,
      sharedAr.practice + `<p>مثال: <strong>noura.ali@cityhospital.local</strong> في مستشفى المدينة العام. هذا الحساب يفضّل العربية.</p>`,
    ]),
  },
  {
    file: 'Hospital-IT-Administrator',
    roleEn: 'Hospital IT Administrator',
    roleAr: 'مسؤول تقنية المعلومات في المنشأة',
    titleEn: 'User guide',
    titleAr: 'دليل المستخدم',
    en: block([
      sharedEn.signIn,
      `<h2>What this role adds</h2>
      <p>You can do everything a Hospital IT User can do, for the same organization only. In addition you see every ticket in the organization, you manage who can follow a ticket, you add hospital users, and you can open organization reports.</p>`,
      `<h2>Your menu</h2>
      <ul>
        <li><strong>Dashboard</strong>, <strong>Create ticket</strong>, <strong>My tickets</strong>, and <strong>Organization tickets</strong>.</li>
        <li><strong>Reports</strong> for your organization: average first response, average resolution, SLA compliance, reopen rate, and breakdowns by module and status. Export CSV for a date range.</li>
        <li><strong>Organizations</strong> shows your facility, its HIS environments, and its users.</li>
        <li><strong>Notifications</strong>, <strong>Knowledge base</strong>, and <strong>My profile</strong>.</li>
      </ul>`,
      `<h2>Work the tickets</h2>
      <ol>
        <li>Use Organization tickets to see every request from your facility, not only the ones you opened.</li>
        <li>Create and reply the same way as a hospital user.</li>
        <li>On a ticket, choose <strong>Who can follow this ticket</strong> when visibility is limited to the requester and selected people. Followers from your organization can then read that ticket.</li>
        <li>Rate, close, or reopen a resolved ticket for your organization, including one opened by a colleague.</li>
      </ol>
      ${ticketFieldsEn}
      <h2>Statuses</h2>
      ${statusEn}`,
      `<h2>Add a user in your organization</h2>
      <ol>
        <li>Open <strong>Organizations</strong> and select your facility.</li>
        <li>Enter the person's name, work email, and a temporary password that meets the password rule.</li>
        <li>Choose Hospital user or Hospital administrator. You cannot create company support accounts, and you cannot add a person to another hospital.</li>
        <li>Ask the person to sign in and change the temporary password from My profile.</li>
      </ol>
      <p>The same page lists HIS environments and versions. Ticket visibility is either all members, or the requester plus selected followers.</p>
      <h2>Reports</h2>
      <p>Set From and To, then review the figures. They are calculated from tickets in that range. Choose <strong>Export CSV</strong> when you need a spreadsheet. The export stays inside your organization.</p>
      <h2>What this role cannot do</h2>
      <ul>
        <li>See another organization's data, including by changing an id in the address.</li>
        <li>Read internal notes or operate the company queue.</li>
        <li>Change SLA policies, publish knowledge articles, or edit system permissions.</li>
      </ul>`,
      sharedEn.practice + `<p>Example: <strong>it.admin@cityhospital.local</strong> for City General Hospital.</p>`,
    ]),
    ar: block([
      sharedAr.signIn,
      `<h2>ما يضيفه هذا الدور</h2>
      <p>تستطيع كل ما يستطيعه مستخدم تقنية المعلومات، داخل منشأتك فقط. بالإضافة إلى ذلك ترى كل تذاكر المنشأة، وتحدد من يتابع التذكرة، وتضيف مستخدمي المنشأة، وتفتح تقارير المنشأة.</p>`,
      `<h2>قائمتك</h2>
      <ul>
        <li><strong>لوحة المعلومات</strong> و<strong>تذكرة جديدة</strong> و<strong>تذاكري</strong> و<strong>تذاكر المنشأة</strong>.</li>
        <li><strong>التقارير</strong> لمنشأتك: متوسط أول استجابة، ومتوسط الحل، والالتزام بمستوى الخدمة، ونسبة إعادة الفتح، والتوزيع حسب الوحدة والحالة. يمكن تصدير CSV لنطاق تاريخ.</li>
        <li><strong>المنشآت</strong> تعرض منشأتك وبيئات النظام ومستخدميها.</li>
        <li><strong>التنبيهات</strong> و<strong>قاعدة المعرفة</strong> و<strong>ملفي</strong>.</li>
      </ul>`,
      `<h2>العمل على التذاكر</h2>
      <ol>
        <li>استخدم تذاكر المنشأة لرؤية كل الطلبات، لا التي فتحتها أنت فقط.</li>
        <li>أنشئ التذكرة واردد بالطريقة نفسها التي يستخدمها مستخدم المنشأة.</li>
        <li>من التذكرة اختر <strong>من يمكنه متابعة هذه التذكرة</strong> عندما تكون الرؤية لمقدم الطلب وأشخاص محددين. عندها يستطيع المتابعون من منشأتك قراءة التذكرة.</li>
        <li>يمكن تقييم تذكرة محلولة أو إغلاقها أو إعادة فتحها حتى إذا فتحها زميل.</li>
      </ol>
      ${ticketFieldsAr}
      <h2>الحالات</h2>
      ${statusAr}`,
      `<h2>إضافة مستخدم في منشأتك</h2>
      <ol>
        <li>افتح <strong>المنشآت</strong> واختر منشأتك.</li>
        <li>أدخل الاسم وبريد العمل وكلمة مرور مؤقتة تحقق شرط كلمة المرور.</li>
        <li>اختر مستخدم منشأة أو مسؤول منشأة. لا يمكنك إنشاء حسابات دعم الشركة، ولا إضافة شخص إلى منشأة أخرى.</li>
        <li>اطلب من الشخص الدخول وتغيير كلمة المرور المؤقتة من ملفه.</li>
      </ol>
      <p>الصفحة نفسها تعرض بيئات النظام وإصداراته. رؤية التذاكر إما لكل الأعضاء، أو لمقدم الطلب والمتابعين المحددين.</p>
      <h2>التقارير</h2>
      <p>حدد «من» و«إلى» ثم راجع الأرقام. تُحسب من تذاكر تلك الفترة. اختر <strong>تصدير CSV</strong> عند الحاجة إلى جدول. يبقى التصدير داخل منشأتك.</p>
      <h2>ما لا يستطيع هذا الدور فعله</h2>
      <ul>
        <li>رؤية بيانات منشأة أخرى، حتى بتغيير الرقم في العنوان.</li>
        <li>قراءة الملاحظات الداخلية أو العمل على قائمة الشركة.</li>
        <li>تغيير سياسات مستوى الخدمة أو نشر مقالات المعرفة أو تعديل صلاحيات النظام.</li>
      </ul>`,
      sharedAr.practice + `<p>مثال: <strong>it.admin@cityhospital.local</strong> لمستشفى المدينة العام.</p>`,
    ]),
  },
  {
    file: 'Support-Agent',
    roleEn: 'Company Support Agent',
    roleAr: 'موظف دعم الشركة',
    titleEn: 'User guide',
    titleAr: 'دليل المستخدم',
    en: block([
      sharedEn.signIn,
      `<h2>Your menu</h2>
      <ul>
        <li><strong>Dashboard</strong> shows unassigned work, tickets assigned to you, critical incidents, overdue tickets, tickets waiting for the hospital, tickets approaching the SLA, and tickets resolved this week. Charts use live ticket data.</li>
        <li><strong>Ticket queue</strong> is work that is not assigned to a person.</li>
        <li><strong>My assigned tickets</strong> and <strong>All tickets</strong>.</li>
        <li><strong>Organizations</strong>, <strong>Support team</strong>, <strong>SLA monitoring</strong>, and <strong>Knowledge base</strong> are available to read.</li>
      </ul>
      <p>You can open the unassigned queue, your team's unassigned tickets, and tickets assigned to you. You cannot update a ticket assigned to a colleague.</p>`,
      `<h2>Take a ticket and update it</h2>
      <ol>
        <li>Open the ticket from the queue or from a notification.</li>
        <li>Choose <strong>Accept ticket</strong>. It is assigned to you. A New ticket becomes Open.</li>
        <li>Set <strong>Change status</strong> to In progress when you start. Allowed moves depend on the current status.</li>
        <li>Use <strong>Public reply</strong> for anything the hospital should read. The first public reply records the response time. An internal note does not.</li>
        <li>Use <strong>Internal note</strong> for troubleshooting that must stay inside the company. The note is labeled and shown on an amber background. The hospital cannot retrieve it.</li>
        <li><strong>Request information</strong> sends a public message and sets Waiting for customer, which pauses the SLA.</li>
        <li><strong>Change priority</strong> requires a reason. <strong>Escalate</strong> requires a reason and can raise the priority to High.</li>
        <li><strong>Resolve</strong> requires a resolution summary. Add the root cause and troubleshooting steps when you know them.</li>
      </ol>
      <h2>Statuses you can set</h2>
      ${statusEn}
      <p>From New you can move to Open, In progress, Waiting for customer, or Escalated. From Open, In progress, Escalated, or Reopened you can also resolve. After Resolved you can close or reopen. You cannot close a ticket that is not resolved; a manager can, with a reason.</p>
      <h2>Service levels</h2>
      ${slaEn}
      <p>SLA monitoring lists tickets that are overdue, due soon, or paused. You can view the targets. A manager changes them.</p>
      <h2>What this role cannot do</h2>
      <ul>
        <li>Assign a ticket to someone else. Accept assigns it to you. A manager reassigns.</li>
        <li>Edit another agent's active ticket.</li>
        <li>Publish knowledge articles, change business hours, export all-organization reports, or open the audit log and administration pages.</li>
      </ul>`,
      sharedEn.practice + `<p>Example: <strong>layla.hassan@hissupport.local</strong>. <strong>omar.saleh@hissupport.local</strong> prefers Arabic.</p>`,
    ]),
    ar: block([
      sharedAr.signIn,
      `<h2>قائمتك</h2>
      <ul>
        <li><strong>لوحة المعلومات</strong> تعرض غير المسنَد، وتذاكرك، والحوادث الحرجة، والمتأخر، وما ينتظر المنشأة، وما يقترب من مستوى الخدمة، وما حُل هذا الأسبوع. الرسوم من بيانات التذاكر الفعلية.</li>
        <li><strong>قائمة الانتظار</strong> هي العمل غير المسنَد إلى شخص.</li>
        <li><strong>تذاكري المسنَدة</strong> و<strong>كل التذاكر</strong>.</li>
        <li><strong>المنشآت</strong> و<strong>فريق الدعم</strong> و<strong>مراقبة مستوى الخدمة</strong> و<strong>قاعدة المعرفة</strong> للقراءة.</li>
      </ul>
      <p>تستطيع فتح قائمة غير المسنَد، وتذاكر فريقك غير المسنَدة، والتذاكر المسنَدة إليك. لا تستطيع تعديل تذكرة مسنَدة إلى زميل.</p>`,
      `<h2>استلام تذكرة وتحديثها</h2>
      <ol>
        <li>افتح التذكرة من القائمة أو من تنبيه.</li>
        <li>اختر <strong>قبول التذكرة</strong>. تُسنَد إليك. التذكرة الجديدة تصبح مفتوحة.</li>
        <li>اضبط <strong>تغيير الحالة</strong> إلى قيد المعالجة عند البدء. الانتقالات المسموحة تعتمد على الحالة الحالية.</li>
        <li>استخدم <strong>رد عام</strong> لكل ما يجب أن تقرأه المنشأة. أول رد عام يسجل زمن الاستجابة. الملاحظة الداخلية لا تسجله.</li>
        <li>استخدم <strong>ملاحظة داخلية</strong> لاستكشاف الأخطاء الذي يبقى داخل الشركة. تظهر الملاحظة بعنوان وخلفية كهرمانية. المنشأة لا تستطيع جلبها.</li>
        <li><strong>طلب معلومات</strong> يرسل رسالة عامة ويجعل الحالة «بانتظار العميل»، فيتوقف مستوى الخدمة.</li>
        <li><strong>تغيير الأولوية</strong> يحتاج سبباً. <strong>تصعيد</strong> يحتاج سبباً وقد يرفع الأولوية إلى عالية.</li>
        <li><strong>حل</strong> يحتاج ملخص الحل. أضف السبب الجذري وخطوات المعالجة عندما تعرفها.</li>
      </ol>
      <h2>الحالات التي تضبطها</h2>
      ${statusAr}
      <p>من «جديدة» يمكن الانتقال إلى مفتوحة أو قيد المعالجة أو بانتظار العميل أو مصعّدة. من مفتوحة أو قيد المعالجة أو مصعّدة أو أُعيد فتحها يمكن أيضاً تسجيل الحل. بعد الحل يمكن الإغلاق أو إعادة الفتح. لا تغلق تذكرة لم تُحل؛ المدير يستطيع ذلك مع سبب.</p>
      <h2>مستوى الخدمة</h2>
      ${slaAr}
      <p>مراقبة مستوى الخدمة تعرض المتأخر وما اقترب استحقاقه وما توقف. تستطيع مشاهدة الأهداف. المدير هو من يغيّرها.</p>
      <h2>ما لا يستطيع هذا الدور فعله</h2>
      <ul>
        <li>إسناد التذكرة إلى شخص آخر. القبول يسندها إليك. المدير يعيد الإسناد.</li>
        <li>تعديل تذكرة زميلك الجارية.</li>
        <li>نشر مقالات المعرفة، أو تغيير ساعات العمل، أو تصدير تقارير كل المنشآت، أو فتح سجل التدقيق والإدارة.</li>
      </ul>`,
      sharedAr.practice + `<p>مثال: <strong>layla.hassan@hissupport.local</strong>. الحساب <strong>omar.saleh@hissupport.local</strong> يفضّل العربية.</p>`,
    ]),
  },
  {
    file: 'Support-Manager',
    roleEn: 'Support Manager',
    roleAr: 'مدير الدعم',
    titleEn: 'User guide',
    titleAr: 'دليل المستخدم',
    en: block([
      sharedEn.signIn,
      `<h2>What this role adds</h2>
      <p>You see every ticket the company supports. You can work a ticket even when it is assigned to an agent. You assign and reassign work, manage the knowledge base, service levels, and teams, and you read reports and the audit log.</p>`,
      `<h2>Your menu</h2>
      <ul>
        <li><strong>Dashboard</strong> includes workload by agent. Use it to see who is carrying open tickets.</li>
        <li><strong>Ticket queue</strong>, <strong>My assigned tickets</strong>, and <strong>All tickets</strong>. Filter by organization, agent, priority, status, type, module, and SLA.</li>
        <li><strong>Organizations</strong> and <strong>Support team</strong>.</li>
        <li><strong>SLA monitoring</strong> to edit targets and business hours, and to list overdue and paused tickets.</li>
        <li><strong>Reports</strong> across organizations, with CSV export.</li>
        <li><strong>Knowledge base</strong> to write and publish articles.</li>
        <li><strong>Audit logs</strong> for assignments, status, priority, and administration. Message text is not stored in the audit log.</li>
      </ul>`,
      `<h2>Balance the queue</h2>
      <ol>
        <li>Open a ticket that needs an owner.</li>
        <li>Choose an active support agent or manager in <strong>Assign</strong>, then confirm. New tickets become Open.</li>
        <li>Reassign the same way when the load should move. The previous owner and the hospital are notified.</li>
        <li>Use the workload table on the dashboard before you move several tickets.</li>
      </ol>
      <h2>Decisions only a manager takes</h2>
      <ul>
        <li>Close a ticket that is not yet resolved. The portal asks for a reason.</li>
        <li>Reopen outside the hospital's reopen window.</li>
        <li>Save SLA minutes and the Sunday–Thursday business calendar. Critical targets use clock time. The others use business hours.</li>
        <li>Create or update a support team.</li>
        <li>Draft, publish, or archive a knowledge article in English or Arabic, tied to an HIS module.</li>
      </ul>
      <h2>Reports worth checking</h2>
      <p>Average first response, average resolution, SLA compliance, and reopen rate. Break the same range down by organization, module, priority, status, and agent. Export CSV for the same dates.</p>
      ${slaEn}
      <h2>What this role cannot do</h2>
      <ul>
        <li>Change the permission matrix or global portal settings such as retention and the signing of new organizations. That is the system administrator.</li>
        <li>Remove the separation between hospitals. A hospital user still cannot see another facility, and still cannot see internal notes.</li>
      </ul>`,
      sharedEn.practice + `<p>Example: <strong>manager@hissupport.local</strong> (Sara Al Qahtani).</p>`,
    ]),
    ar: block([
      sharedAr.signIn,
      `<h2>ما يضيفه هذا الدور</h2>
      <p>ترى كل التذاكر التي تدعمها الشركة. تستطيع العمل على تذكرة حتى إذا كانت مسنَدة إلى موظف. تسند العمل وتعيد إسناده، وتدير قاعدة المعرفة ومستوى الخدمة والفرق، وتقرأ التقارير وسجل التدقيق.</p>`,
      `<h2>قائمتك</h2>
      <ul>
        <li><strong>لوحة المعلومات</strong> تتضمن حمل العمل لكل موظف. استخدمها لمعرفة من يحمل تذاكر مفتوحة.</li>
        <li><strong>قائمة الانتظار</strong> و<strong>تذاكري المسنَدة</strong> و<strong>كل التذاكر</strong>. صفِّ حسب المنشأة والموظف والأولوية والحالة والنوع والوحدة ومستوى الخدمة.</li>
        <li><strong>المنشآت</strong> و<strong>فريق الدعم</strong>.</li>
        <li><strong>مراقبة مستوى الخدمة</strong> لتعديل الأهداف وساعات العمل، ولعرض المتأخر والمتوقف.</li>
        <li><strong>التقارير</strong> عبر المنشآت، مع تصدير CSV.</li>
        <li><strong>قاعدة المعرفة</strong> لكتابة المقالات ونشرها.</li>
        <li><strong>سجل التدقيق</strong> للإسناد والحالة والأولوية والإدارة. نص الرسالة لا يُخزَّن في سجل التدقيق.</li>
      </ul>`,
      `<h2>موازنة القائمة</h2>
      <ol>
        <li>افتح تذكرة تحتاج إلى مسؤول.</li>
        <li>اختر موظف دعم أو مدير دعم نشطاً من <strong>إسناد</strong> ثم أكّد. التذاكر الجديدة تصبح مفتوحة.</li>
        <li>أعد الإسناد بالطريقة نفسها عندما يجب نقل الحمل. يُنبَّه المالك السابق والمنشأة.</li>
        <li>راجع جدول حمل العمل في اللوحة قبل نقل عدة تذاكر.</li>
      </ol>
      <h2>قرارات المدير</h2>
      <ul>
        <li>إغلاق تذكرة لم تُحل بعد. تطلب البوابة سبباً.</li>
        <li>إعادة الفتح خارج مدة إعادة الفتح المتاحة للمنشأة.</li>
        <li>حفظ دقائق مستوى الخدمة وتقويم الأحد إلى الخميس. الأهداف الحرجة بالوقت الفعلي. الباقي بساعات العمل.</li>
        <li>إنشاء فريق دعم أو تحديثه.</li>
        <li>مسودة مقال معرفة أو نشره أو أرشفته بالعربية أو الإنجليزية، مربوطاً بوحدة من النظام.</li>
      </ul>
      <h2>تقارير تستحق المراجعة</h2>
      <p>متوسط أول استجابة، ومتوسط الحل، والالتزام بمستوى الخدمة، ونسبة إعادة الفتح. افصل الفترة نفسها حسب المنشأة والوحدة والأولوية والحالة والموظف. صدّر CSV للتواريخ نفسها.</p>
      ${slaAr}
      <h2>ما لا يستطيع هذا الدور فعله</h2>
      <ul>
        <li>تغيير مصفوفة الصلاحيات أو إعدادات البوابة العامة مثل الاحتفاظ وإضافة المنشآت الجديدة. ذلك لمدير النظام.</li>
        <li>إلغاء الفصل بين المنشآت. مستخدم المنشأة يظل عاجزاً عن رؤية منشأة أخرى، وعن رؤية الملاحظات الداخلية.</li>
      </ul>`,
      sharedAr.practice + `<p>مثال: <strong>manager@hissupport.local</strong> (سارة القحطاني).</p>`,
    ]),
  },
  {
    file: 'System-Administrator',
    roleEn: 'System Administrator',
    roleAr: 'مدير النظام',
    titleEn: 'User guide',
    titleAr: 'دليل المستخدم',
    en: block([
      sharedEn.signIn,
      `<h2>Scope</h2>
      <p>You have the support manager's ticket, report, knowledge, SLA, and audit tools, for every organization. You also manage facilities, every user, the permission matrix, and portal settings. The product still hides internal notes from hospital users and still refuses cross-organization access for hospital accounts.</p>`,
      `<h2>Your menu</h2>
      <p>Support operations, the ticket queue, assigned tickets, all tickets, organizations, support team, SLA monitoring, reports, knowledge base, audit logs, and <strong>Administration</strong>.</p>`,
      `<h2>Organizations and users</h2>
      <ol>
        <li>Open <strong>Organizations</strong> to review each hospital, clinic, medical center, or dispensary: code, contact, team, ticket visibility, environments, and open-ticket count.</li>
        <li>Open <strong>Administration</strong> to see every user, or add a hospital user from that organization's page.</li>
        <li>Company accounts are Support agent, Support manager, or System administrator. Hospital accounts stay tied to one organization.</li>
        <li>Deactivating a user signs that user out, because the security stamp changes.</li>
      </ol>`,
      `<h2>Portal settings</h2>
      <p>In Administration, save only the settings you intend to change:</p>
      <ul>
        <li>Portal name and default time zone. Times are stored in UTC and shown in the organization's zone. The default zone is Asia/Riyadh.</li>
        <li>Reopen window in days, and whether hospitals may reopen.</li>
        <li>Maximum attachment size in MB (the portal keeps this between 1 and 25).</li>
        <li>SLA warning minutes. The monitor uses this lead time before a deadline.</li>
        <li>How many days to keep attachments and audit records.</li>
      </ul>
      <h2>Permissions</h2>
      <p>The matrix lists each permission against the five roles. Tick a cell and save. The System administrator role must keep “Manage portal settings”. A permission allows an action; the ticket query still limits which rows a person can load. Hiding a button is not the security check.</p>
      <h2>Service levels, knowledge, and audit</h2>
      ${slaEn}
      <p>Publish an article only after the steps are safe to show to hospitals. Draft articles stay hidden from them. Use Audit logs to review who assigned a ticket, changed a status or priority, or changed administration. Search does not display ticket message bodies.</p>
      <h2>Operate carefully</h2>
      <ul>
        <li>Do not put SMTP passwords or the JWT signing key in the portal screens. Those stay in server configuration. If mail is not configured, in-app notifications still work.</li>
        <li>Turn demonstration data off outside a local environment. The practice password must not be used for a real hospital.</li>
        <li>Keep the “no patient data” rule in every organization you onboard.</li>
      </ul>`,
      sharedEn.practice + `<p>Example: <strong>admin@hissupport.local</strong>.</p>`,
    ]),
    ar: block([
      sharedAr.signIn,
      `<h2>النطاق</h2>
      <p>لديك أدوات مدير الدعم للتذاكر والتقارير والمعرفة ومستوى الخدمة والتدقيق، لكل المنشآت. وتدير أيضاً المنشآت وكل المستخدمين ومصفوفة الصلاحيات وإعدادات البوابة. المنتج يظل يخفي الملاحظات الداخلية عن مستخدمي المنشآت، ويرفض وصول حساب المنشأة إلى منشأة أخرى.</p>`,
      `<h2>قائمتك</h2>
      <p>عمليات الدعم، وقائمة الانتظار، والتذاكر المسنَدة، وكل التذاكر، والمنشآت، وفريق الدعم، ومراقبة مستوى الخدمة، والتقارير، وقاعدة المعرفة، وسجل التدقيق، و<strong>الإدارة</strong>.</p>`,
      `<h2>المنشآت والمستخدمون</h2>
      <ol>
        <li>افتح <strong>المنشآت</strong> لمراجعة كل مستشفى أو عيادة أو مركز طبي أو مستوصف: الرمز، وجهة الاتصال، والفريق، ورؤية التذاكر، والبيئات، وعدد التذاكر المفتوحة.</li>
        <li>افتح <strong>الإدارة</strong> لرؤية كل المستخدمين، أو أضف مستخدم منشأة من صفحة تلك المنشأة.</li>
        <li>حسابات الشركة هي موظف دعم أو مدير دعم أو مدير نظام. حسابات المنشأة تبقى مربوطة بمنشأة واحدة.</li>
        <li>إيقاف المستخدم يُخرج جلسته، لأن ختم الأمان يتغير.</li>
      </ol>`,
      `<h2>إعدادات البوابة</h2>
      <p>في الإدارة، احفظ الإعدادات التي تقصد تغييرها فقط:</p>
      <ul>
        <li>اسم البوابة والمنطقة الزمنية الافتراضية. الأوقات تُخزَّن بالتوقيت العالمي وتُعرض بمنطقة المنشأة. الافتراضي آسيا/الرياض.</li>
        <li>مدة إعادة الفتح بالأيام، وهل يُسمح للمنشآت بإعادة الفتح.</li>
        <li>الحد الأقصى لحجم المرفق بالميغابايت (تُبقي البوابة القيمة بين 1 و25).</li>
        <li>دقائق التنبيه قبل مستوى الخدمة. تستخدم المراقبة هذه المهلة قبل الموعد.</li>
        <li>عدد أيام الاحتفاظ بالمرفقات وسجلات التدقيق.</li>
      </ul>
      <h2>الصلاحيات</h2>
      <p>تعرض المصفوفة كل صلاحية أمام الأدوار الخمسة. حدّد الخلية ثم احفظ. يجب أن يحتفظ دور مدير النظام بصلاحية «إدارة إعدادات البوابة». الصلاحية تسمح بالإجراء، واستعلام التذاكر ما زال يحدّد الصفوف التي يستطيع الشخص تحميلها. إخفاء زر ليس فحص الأمان.</p>
      <h2>مستوى الخدمة والمعرفة والتدقيق</h2>
      ${slaAr}
      <p>انشر المقال بعد التأكد أن الخطوات آمنة للعرض على المنشآت. المسودات تبقى مخفية عنهم. استخدم سجل التدقيق لمعرفة من أسند تذكرة أو غيّر حالة أو أولوية أو غيّر الإدارة. البحث لا يعرض نصوص رسائل التذاكر.</p>
      <h2>اعمل بحذر</h2>
      <ul>
        <li>لا تضع كلمات مرور البريد أو مفتاح التوقيع في شاشات البوابة. تبقى في إعداد الخادم. إذا لم يُضبط البريد، تبقى تنبيهات النظام تعمل.</li>
        <li>أوقف بيانات العرض خارج البيئة المحلية. لا تُستخدم كلمة مرور التجربة لمستشفى حقيقي.</li>
        <li>أبقِ قاعدة «لا بيانات مرضى» في كل منشأة تضيفها.</li>
      </ul>`,
      sharedAr.practice + `<p>مثال: <strong>admin@hissupport.local</strong>.</p>`,
    ]),
  },
]

for (const guide of guides) {
  writeFileSync(join(htmlDir, `${guide.file}-English.html`), page({
    lang: 'en', dir: 'ltr', title: guide.titleEn, role: guide.roleEn, body: guide.en,
  }), 'utf8')
  writeFileSync(join(htmlDir, `${guide.file}-Arabic.html`), page({
    lang: 'ar', dir: 'rtl', title: guide.titleAr, role: guide.roleAr, body: guide.ar,
  }), 'utf8')
}

console.log(`Wrote ${guides.length * 2} HTML files`)
