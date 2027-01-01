// What the front page and the help page say about the KillerBench window, in every language. The English text is in the pages.
(function () {
  function add(keys, texts) {
    Object.keys(texts).forEach(function (locale) {
      if (!I18N[locale]) return;
      keys.forEach(function (key, i) { I18N[locale][key] = texts[locale][i]; });
    });
  }

  add(["win_tabs", "win_page", "win_output", "win_log", "win_buttons", "win_report"], {
  "ar": [
    "الرئيسي والمجالات الاثنا عشر والمحفوظات علامات تبويب في الشريط الجانبي، وتتصل العلامة المفتوحة بصفحتها. تعرض الصفحة الرئيسية مقدار ما فُحص وما عُثر عليه فوق صورة لكمبيوتر: انقر على الجزء الذي يعمل بشكل غير سليم، وسيفحصه KillerBench. تعرض صفحة المجال فحوصاتها، ويحصل كل فحص تفتحه على علامة تبويب خاصة به تضم خياراته. تتوسع صفوف المحفوظات في مكانها مع زرّي التقرير الكامل والمخرجات الخام. يبحث Ctrl+K في الأدوات ومجالات التشخيص والأدلة المحمّلة في مجموعات منفصلة، ويفتح Ctrl+1 حتى Ctrl+3 الرئيسي والمجال الحالي والمحفوظات.",
    "يعرض KillerBench صفحة واحدة في كل مرة: اختر قسمًا من الشريط الجانبي، واضبط خيارات الأداة، واقرأ مخرجاتها في المكان نفسه.",
    "تُفتح المخرجات مكان خيارات الأداة. اضغط F2 لإظهارها أو إخفائها. ولها عرضان.",
    "يُفتح سجل النشاط أسفل الصفحة بجانب أزرار التطبيق، ويسجّل ما فعله KillerBench في هذه الجلسة. اضغط F3 لإظهاره أو إخفائه.",
    "تفتح الأزرار الموجودة أسفل الشريط الجانبي سجل النشاط واختصارات لوحة المفاتيح ومنتقي اللغة ومنتقي السمة وإعدادات التطبيق. ويضم KillerBench 15 سمة و30 لغة.",
    "يبدأ التقرير بعدد المشكلات التي عُثر عليها، ثم جدول فيه صف لكل فحص: حالته واسمه وما وجده. ويفتح زر <strong>التفاصيل التقنية</strong> البقية:"
  ],
  "bn": [
    "হোম, বারোটি এলাকা এবং ইতিহাস সাইডবারের ট্যাব, আর খোলা ট্যাবটি তার পাতার সঙ্গে জুড়ে থাকে। হোমে একটি পিসির ছবির উপরে দেখা যায় কতটা পরীক্ষা হয়েছে ও কী পাওয়া গেছে: যে অংশে সমস্যা হচ্ছে সেটিতে ক্লিক করুন, KillerBench সেটি পরীক্ষা করবে। এলাকার পাতায় তার পরীক্ষাগুলোর তালিকা থাকে, আর খোলা প্রতিটি পরীক্ষা তার বিকল্পসহ নিজস্ব ট্যাব পায়। ইতিহাসের সারিগুলো জায়গাতেই খোলে, সঙ্গে সম্পূর্ণ প্রতিবেদন ও কাঁচা আউটপুটের বোতাম। Ctrl+K আলাদা দলে টুল, ডায়াগনস্টিক এলাকা এবং লোড করা প্রমাণ খোঁজে, আর Ctrl+1 থেকে Ctrl+3 হোম, বর্তমান এলাকা ও ইতিহাস খোলে।",
    "KillerBench একবারে একটি পাতা দেখায়: সাইডবার থেকে একটি বিভাগ বেছে নিন, টুলের বিকল্প সেট করুন এবং একই জায়গায় তার আউটপুট পড়ুন।",
    "আউটপুট টুলের বিকল্পগুলোর জায়গায় খোলে। F2 দিয়ে এটি দেখান বা লুকান। এর দুটি ভিউ আছে।",
    "কার্যক্রম লগ পাতার নিচে, অ্যাপের বোতামগুলোর পাশে খোলে এবং এই সেশনে KillerBench কী করেছে তা রেকর্ড করে। F3 দিয়ে এটি দেখান বা লুকান।",
    "সাইডবারের নিচের বোতামগুলো কার্যক্রম লগ, কীবোর্ড শর্টকাট, ভাষা নির্বাচক, থিম নির্বাচক এবং অ্যাপ সেটিংস খোলে। KillerBench-এ ১৫টি থিম ও ৩০টি ভাষা আছে।",
    "প্রতিবেদন শুরু হয় পাওয়া সমস্যার সংখ্যা দিয়ে, তারপর একটি টেবিল, যাতে প্রতিটি পরীক্ষার জন্য একটি সারি থাকে: তার অবস্থা, নাম এবং কী পাওয়া গেছে। <strong>প্রযুক্তিগত বিবরণ</strong> বাকিটুকু খোলে:"
  ],
  "cs": [
    "Domů, dvanáct oblastí a Historie jsou karty na postranním panelu a otevřená karta navazuje na svou stránku. Domů nad obrázkem počítače ukazuje, kolik se zkontrolovalo a co se našlo: klikněte na část, která zlobí, a KillerBench ji zkontroluje. Stránka oblasti uvádí své kontroly a každá otevřená kontrola má vlastní kartu se svými možnostmi. Řádky Historie se rozbalují na místě, s tlačítky Úplná zpráva a Surový výstup. Ctrl+K hledá nástroje, diagnostické oblasti a načtené důkazy v samostatných skupinách a Ctrl+1 až Ctrl+3 otevřou Domů, aktuální oblast a Historii.",
    "KillerBench zobrazuje vždy jednu stránku: na postranním panelu vyberte sekci, nastavte možnosti nástroje a na stejném místě si přečtěte jeho výstup.",
    "Výstup se otevře místo možností nástroje. Klávesou F2 jej zobrazíte nebo skryjete. Má dvě zobrazení.",
    "Protokol činnosti se otevírá pod stránkou, vedle tlačítek aplikace, a zaznamenává, co KillerBench v této relaci udělal. Klávesou F3 jej zobrazíte nebo skryjete.",
    "Tlačítka v dolní části postranního panelu otevírají protokol činnosti, klávesové zkratky, výběr jazyka, výběr motivu a Nastavení aplikace. KillerBench má 15 motivů a 30 jazyků.",
    "Zpráva začíná počtem nalezených problémů, po něm následuje tabulka s jedním řádkem pro každou kontrolu: její stav, název a co zjistila. Tlačítko <strong>Technické podrobnosti</strong> otevře zbytek:"
  ],
  "de": [
    "Start, die zwölf Bereiche und der Verlauf sind Tabs in der Seitenleiste, und der offene Tab geht in seine Seite über. Start zeigt über dem Bild eines PCs, wie viel geprüft und was dabei gefunden wurde: Klicken Sie auf den Teil, der Probleme macht, und KillerBench prüft ihn. Eine Bereichsseite listet ihre Prüfungen auf, und jede geöffnete Prüfung erhält einen eigenen Tab mit ihren Optionen. Verlaufszeilen klappen an Ort und Stelle auf, mit den Schaltflächen Vollständiger Bericht und Rohausgabe. Strg+K durchsucht Tools, Diagnosebereiche und geladene Nachweise in getrennten Gruppen, und Strg+1 bis Strg+3 öffnen Start, den aktuellen Bereich und den Verlauf.",
    "KillerBench zeigt immer eine Seite: Wählen Sie in der Seitenleiste einen Bereich, legen Sie die Optionen des Werkzeugs fest und lesen Sie die Ausgabe an derselben Stelle.",
    "Die Ausgabe öffnet sich anstelle der Werkzeugoptionen. F2 blendet sie ein oder aus. Sie hat zwei Ansichten.",
    "Das Aktivitätsprotokoll öffnet sich unter der Seite, neben den App-Schaltflächen, und hält fest, was KillerBench in dieser Sitzung getan hat. F3 blendet es ein oder aus.",
    "Die Schaltflächen am Fuß der Seitenleiste öffnen das Aktivitätsprotokoll, die Tastenkürzel, die Sprachauswahl, die Designauswahl und die App-Einstellungen. KillerBench bietet 15 Designs und 30 Sprachen.",
    "Der Bericht beginnt mit der Zahl der gefundenen Probleme. Darauf folgt eine Tabelle mit einer Zeile für jede Prüfung: Status, Name und Ergebnis. <strong>Technische Details</strong> öffnet den Rest:"
  ],
  "es": [
    "Inicio, las doce áreas e Historial son pestañas de la barra lateral, y la pestaña abierta se une a su página. Inicio muestra cuánto se comprobó y qué se encontró, encima del dibujo de un PC: haz clic en la parte que falla y KillerBench la comprobará. La página de un área enumera sus comprobaciones, y cada comprobación que abres tiene su propia pestaña con sus opciones. Las filas del Historial se abren en su sitio, con los botones Informe completo y Salida sin procesar. Ctrl+K busca herramientas, áreas de diagnóstico y evidencia cargada en grupos separados, y Ctrl+1 a Ctrl+3 abren Inicio, el área actual e Historial.",
    "KillerBench muestra una página cada vez: elige una sección en la barra lateral, configura las opciones de la herramienta y lee su salida en el mismo lugar.",
    "La salida se abre en lugar de las opciones de la herramienta. Pulsa F2 para mostrarla u ocultarla. Tiene dos vistas.",
    "El registro de actividad se abre debajo de la página, junto a los botones de la aplicación, y anota lo que KillerBench hizo en esta sesión. Pulsa F3 para mostrarlo u ocultarlo.",
    "Los botones al pie de la barra lateral abren el registro de actividad, los atajos de teclado, el selector de idioma, el selector de tema y la Configuración de la aplicación. KillerBench tiene 15 temas y 30 idiomas.",
    "El informe empieza con el número de problemas encontrados, seguido de una tabla con una fila para cada comprobación: su estado, su nombre y lo que encontró. <strong>Detalles técnicos</strong> abre el resto:"
  ],
  "fa": [
    "خانه، دوازده حوزه و تاریخچه زبانه‌های نوار کناری هستند و زبانه باز به صفحه خودش وصل می‌شود. خانه بالای تصویر یک رایانه نشان می‌دهد چه مقدار بررسی شده و چه چیزی پیدا شده است: روی بخشی که مشکل دارد کلیک کنید تا KillerBench آن را بررسی کند. صفحه هر حوزه بررسی‌هایش را فهرست می‌کند و هر بررسی که باز کنید زبانه خودش را با گزینه‌هایش دارد. ردیف‌های تاریخچه در همان جا باز می‌شوند و دکمه‌های گزارش کامل و خروجی خام دارند. Ctrl+K ابزارها، حوزه‌های تشخیصی و شواهد بارگذاری‌شده را در گروه‌های جداگانه جست‌وجو می‌کند و Ctrl+1 تا Ctrl+3 خانه، حوزه فعلی و تاریخچه را باز می‌کنند.",
    "KillerBench هر بار یک صفحه را نشان می‌دهد: یک بخش را در نوار کناری انتخاب کنید، گزینه‌های ابزار را تنظیم کنید و خروجی آن را در همان جا بخوانید.",
    "خروجی به جای گزینه‌های ابزار باز می‌شود. F2 را بزنید تا نمایش یا پنهان شود. خروجی دو نما دارد.",
    "گزارش فعالیت زیر صفحه و کنار دکمه‌های برنامه باز می‌شود و آنچه KillerBench در این نشست انجام داده را ثبت می‌کند. F3 را بزنید تا نمایش یا پنهان شود.",
    "دکمه‌های پایین نوار کناری، گزارش فعالیت، میان‌برهای صفحه‌کلید، انتخاب‌گر زبان، انتخاب‌گر زمینه و تنظیمات برنامه را باز می‌کنند. KillerBench 15 زمینه و 30 زبان دارد.",
    "گزارش با تعداد مشکلات پیداشده شروع می‌شود و سپس جدولی می‌آید که برای هر بررسی یک ردیف دارد: وضعیت، نام و آنچه پیدا کرده است. <strong>جزئیات فنی</strong> بقیه را باز می‌کند:"
  ],
  "fr": [
    "Accueil, les douze domaines et l'Historique sont des onglets de la barre latérale, et l'onglet ouvert rejoint sa page. Accueil montre la part des vérifications effectuées et ce qu'elles ont trouvé, au-dessus du dessin d'un PC : cliquez sur la partie qui pose problème, et KillerBench la vérifie. La page d'un domaine liste ses vérifications, et chaque vérification ouverte a son propre onglet avec ses options. Les lignes de l'Historique s'ouvrent sur place, avec les boutons Rapport complet et Sortie brute. Ctrl+K recherche les outils, les domaines de diagnostic et les preuves chargées dans des groupes distincts, et Ctrl+1 à Ctrl+3 ouvrent Accueil, le domaine en cours et l'Historique.",
    "KillerBench affiche une page à la fois : choisissez une section dans la barre latérale, réglez les options de l'outil et lisez sa sortie au même endroit.",
    "La sortie s'ouvre à la place des options de l'outil. F2 permet de l'afficher ou de la masquer. Elle a deux vues.",
    "Le journal d'activité s'ouvre sous la page, à côté des boutons de l'application, et consigne ce que KillerBench a fait pendant cette session. F3 permet de l'afficher ou de le masquer.",
    "Les boutons au bas de la barre latérale ouvrent le journal d'activité, les raccourcis clavier, le sélecteur de langue, le sélecteur de thème et les Paramètres de l'application. KillerBench propose 15 thèmes et 30 langues.",
    "Le rapport commence par le nombre de problèmes trouvés, suivi d'un tableau avec une ligne par vérification : son état, son nom et ce qu'elle a trouvé. <strong>Détails techniques</strong> ouvre le reste :"
  ],
  "he": [
    "בית, שנים-עשר התחומים והיסטוריה הם כרטיסיות בסרגל הצד, והכרטיסייה הפתוחה מתחברת לעמוד שלה. בית מציג כמה נבדק ומה נמצא, מעל ציור של מחשב: לוחצים על החלק שמתנהג בצורה לא תקינה, ו-KillerBench בודק אותו. עמוד תחום מציג את רשימת הבדיקות שלו, וכל בדיקה שפותחים מקבלת כרטיסייה משלה עם האפשרויות שלה. שורות ההיסטוריה נפתחות במקומן, עם הכפתורים דוח מלא ופלט גולמי. Ctrl+K מחפש כלים, תחומי אבחון וראיות שנטענו בקבוצות נפרדות, ו-Ctrl+1 עד Ctrl+3 פותחים את בית, את התחום הנוכחי ואת היסטוריה.",
    "KillerBench מציג עמוד אחד בכל פעם: בוחרים קטע בסרגל הצד, מגדירים את אפשרויות הכלי וקוראים את הפלט שלו באותו מקום.",
    "הפלט נפתח במקום אפשרויות הכלי. מקש F2 מציג או מסתיר אותו. יש לו שתי תצוגות.",
    "יומן הפעילות נפתח מתחת לעמוד, ליד כפתורי היישום, ומתעד מה KillerBench עשה בהפעלה הזו. מקש F3 מציג או מסתיר אותו.",
    "הכפתורים בתחתית סרגל הצד פותחים את יומן הפעילות, את קיצורי המקלדת, את בורר השפות, את בורר ערכות הנושא ואת הגדרות היישום. ל-KillerBench יש 15 ערכות נושא ו-30 שפות.",
    "הדוח מתחיל במספר הבעיות שנמצאו, ואחריו טבלה עם שורה לכל בדיקה: המצב שלה, השם שלה ומה שהיא מצאה. הכפתור <strong>פרטים טכניים</strong> פותח את השאר:"
  ],
  "hi": [
    "होम, बारह क्षेत्र और इतिहास साइडबार में टैब हैं, और खुला टैब अपने पृष्ठ से जुड़ा रहता है। होम एक पीसी के चित्र के ऊपर दिखाता है कि कितनी जाँच हुई और क्या मिला: जो हिस्सा गड़बड़ कर रहा है उस पर क्लिक करें, और KillerBench उसकी जाँच करता है। क्षेत्र पृष्ठ अपनी जाँचों की सूची दिखाता है, और आपकी खोली हर जाँच को उसके विकल्पों के साथ अपना टैब मिलता है। इतिहास की पंक्तियाँ वहीं खुलती हैं, जिनमें पूरी रिपोर्ट और कच्चा आउटपुट बटन होते हैं। Ctrl+K टूल, निदान क्षेत्र और लोड किए गए साक्ष्य को अलग-अलग समूहों में खोजता है, और Ctrl+1 से Ctrl+3 तक होम, मौजूदा क्षेत्र और इतिहास खोलते हैं।",
    "KillerBench एक बार में एक पृष्ठ दिखाता है: साइडबार में अनुभाग चुनें, टूल के विकल्प सेट करें, और उसका आउटपुट उसी जगह पढ़ें।",
    "आउटपुट टूल के विकल्पों की जगह खुलता है। उसे दिखाने या छिपाने के लिए F2 दबाएँ। उसके दो दृश्य हैं।",
    "गतिविधि लॉग पृष्ठ के नीचे, ऐप बटनों के बगल में खुलता है और दर्ज करता है कि इस सत्र में KillerBench ने क्या किया। उसे दिखाने या छिपाने के लिए F3 दबाएँ।",
    "साइडबार के नीचे के बटन गतिविधि लॉग, कीबोर्ड शॉर्टकट, भाषा चयनकर्ता, थीम चयनकर्ता और ऐप सेटिंग खोलते हैं। KillerBench में 15 थीम और 30 भाषाएँ हैं।",
    "रिपोर्ट मिली हुई समस्याओं की संख्या से शुरू होती है, फिर एक तालिका आती है जिसमें हर जाँच की एक पंक्ति होती है: उसकी स्थिति, उसका नाम और उसे क्या मिला। <strong>तकनीकी विवरण</strong> बाकी हिस्सा खोलता है:"
  ],
  "hu": [
    "A Kezdőlap, a tizenkét terület és az Előzmények lapfülek az oldalsávon, és a megnyitott fül egybeolvad az oldalával. A Kezdőlapon egy számítógép rajza felett látható, mennyi ellenőrzés futott le, és mit találtak: kattintson a hibásan működő részre, és a KillerBench ellenőrzi. Egy terület oldala felsorolja az ellenőrzéseit, és minden megnyitott ellenőrzés saját lapot kap a beállításaival. Az Előzmények sorai helyben nyílnak meg, Teljes jelentés és Nyers kimenet gombokkal. A Ctrl+K külön csoportokban keres eszközöket, diagnosztikai területeket és betöltött bizonyítékokat, a Ctrl+1, Ctrl+2 és Ctrl+3 pedig a Kezdőlapot, az aktuális területet és az Előzményeket nyitja meg.",
    "A KillerBench egyszerre egy oldalt mutat: válasszon egy szakaszt az oldalsávon, adja meg az eszköz beállításait, és olvassa el a kimenetét ugyanott.",
    "A kimenet az eszköz beállításainak helyén nyílik meg. Az F2 megjeleníti vagy elrejti. Két nézete van.",
    "A tevékenységnapló az oldal alatt, az alkalmazás gombjai mellett nyílik meg, és rögzíti, mit végzett a KillerBench ebben a munkamenetben. Az F3 megjeleníti vagy elrejti.",
    "Az oldalsáv alján lévő gombok a tevékenységnaplót, a gyorsbillentyűket, a nyelvválasztót, a témaválasztót és az Alkalmazásbeállításokat nyitják meg. A KillerBench 15 témát és 30 nyelvet kínál.",
    "A jelentés a talált problémák számával kezdődik, majd egy táblázat következik, amelyben minden ellenőrzésnek egy sora van: az állapota, a neve és az, hogy mit talált. A <strong>Technikai részletek</strong> gomb megnyitja a többit:"
  ],
  "id": [
    "Beranda, dua belas area, dan Riwayat adalah tab di bilah samping, dan tab yang terbuka menyatu dengan halamannya. Beranda menampilkan seberapa banyak yang sudah diperiksa dan apa yang ditemukan, di atas gambar PC: klik bagian yang bermasalah, dan KillerBench akan memeriksanya. Halaman area mencantumkan pemeriksaannya, dan setiap pemeriksaan yang dibuka mendapat tab sendiri beserta opsinya. Baris Riwayat terbuka di tempat, dengan tombol Laporan lengkap dan Keluaran mentah. Ctrl+K mencari alat, area diagnostik, dan bukti yang dimuat dalam grup terpisah, dan Ctrl+1 sampai Ctrl+3 membuka Beranda, area saat ini, dan Riwayat.",
    "KillerBench menampilkan satu halaman setiap kali: pilih bagian di bilah samping, atur opsi alat, dan baca keluarannya di tempat yang sama.",
    "Keluaran terbuka menggantikan opsi alat. Tekan F2 untuk menampilkan atau menyembunyikannya. Keluaran memiliki dua tampilan.",
    "Log aktivitas terbuka di bawah halaman, di samping tombol aplikasi, dan mencatat apa yang dilakukan KillerBench dalam sesi ini. Tekan F3 untuk menampilkan atau menyembunyikannya.",
    "Tombol di bagian bawah bilah samping membuka log aktivitas, pintasan keyboard, pemilih bahasa, pemilih tema, dan Pengaturan Aplikasi. KillerBench memiliki 15 tema dan 30 bahasa.",
    "Laporan dimulai dengan jumlah masalah yang ditemukan, lalu tabel dengan satu baris untuk setiap pemeriksaan: status, nama, dan temuannya. <strong>Detail teknis</strong> membuka sisanya:"
  ],
  "it": [
    "Home, le dodici aree e la Cronologia sono schede della barra laterale, e la scheda aperta si unisce alla sua pagina. Home mostra quanto è stato controllato e che cosa è stato trovato, sopra il disegno di un PC: fai clic sulla parte che dà problemi e KillerBench la controlla. La pagina di un'area elenca i suoi controlli, e ogni controllo aperto ha una propria scheda con le sue opzioni. Le righe della Cronologia si aprono sul posto, con i pulsanti Rapporto completo e Output grezzo. Ctrl+K cerca strumenti, aree diagnostiche ed evidenze caricate in gruppi separati, e Ctrl+1, Ctrl+2 e Ctrl+3 aprono Home, l'area corrente e la Cronologia.",
    "KillerBench mostra una pagina alla volta: scegli una sezione nella barra laterale, imposta le opzioni dello strumento e leggi il suo output nello stesso punto.",
    "L'output si apre al posto delle opzioni dello strumento. Premi F2 per mostrarlo o nasconderlo. Ha due viste.",
    "Il registro attività si apre sotto la pagina, accanto ai pulsanti dell'app, e annota ciò che KillerBench ha fatto in questa sessione. Premi F3 per mostrarlo o nasconderlo.",
    "I pulsanti in fondo alla barra laterale aprono il registro attività, le scorciatoie da tastiera, il selettore della lingua, il selettore del tema e le Impostazioni app. KillerBench offre 15 temi e 30 lingue.",
    "Il rapporto inizia con il numero di problemi trovati, seguito da una tabella con una riga per ogni controllo: il suo stato, il suo nome e cosa ha trovato. <strong>Dettagli tecnici</strong> apre il resto:"
  ],
  "ja": [
    "ホーム、12 の領域、履歴はサイドバーのタブで、開いているタブはそのページとつながって表示されます。ホームでは PC のイラストの上に、どこまでチェックしたかと見つかった内容が表示され、調子の悪い部分をクリックすると KillerBench がチェックします。領域ページにはチェックが一覧表示され、開いたチェックごとにオプションを備えた専用のタブが表示されます。履歴の行はその場で開き、レポート全文と生の出力のボタンが表示されます。Ctrl+K はツール、診断領域、読み込んだ証拠をグループ別に検索し、Ctrl+1 から Ctrl+3 でホーム、現在の領域、履歴を開きます。",
    "KillerBench は一度に 1 つのページを表示します。サイドバーでセクションを選び、ツールのオプションを設定し、同じ場所で出力を読みます。",
    "出力はツールのオプションの代わりに開きます。F2 で表示と非表示を切り替えます。表示は 2 種類あります。",
    "アクティビティ ログはページの下、アプリのボタンの横に開き、このセッションで KillerBench が行ったことが記録されます。F3 で表示と非表示を切り替えます。",
    "サイドバー下部のボタンから、アクティビティ ログ、キーボード ショートカット、言語の選択、テーマの選択、アプリの設定を開けます。KillerBench には 15 のテーマと 30 の言語があります。",
    "レポートの最初に見つかった問題の数が示され、続く表にはチェックごとに 1 行ずつ、状態、名前、見つかった内容が並びます。<strong>技術的な詳細</strong> を押すと残りが開きます。"
  ],
  "kk": [
    "Басты бет, он екі аймақ және Тарих бүйірлік панельдегі қойындылар болып тұрады, ал ашық қойынды өз бетімен бірігіп көрінеді. Басты бет компьютер суретінің үстінде қанша тексерілгенін және не табылғанын көрсетеді: ақаулы бөлігін басыңыз, KillerBench оны тексереді. Аймақ беті өз тексерулерін тізеді, ал ашылған әр тексерудің параметрлері бар өз қойындысы болады. Тарих жолдары сол жерде ашылады, Толық есеп және Шикі шығыс батырмаларымен. Ctrl+K құралдарды, диагностикалық аймақтарды және жүктелген дәлелдерді бөлек топтарда іздейді, ал Ctrl+1, Ctrl+2 және Ctrl+3 Басты бетті, ағымдағы аймақты және Тарихты ашады.",
    "KillerBench бір уақытта бір бетті көрсетеді: бүйірлік панельден бөлімді таңдаңыз, құрал параметрлерін орнатыңыз және оның шығысын сол жерде оқыңыз.",
    "Шығыс құрал параметрлерінің орнына ашылады. Оны F2 арқылы көрсетіңіз немесе жасырыңыз. Оның екі көрінісі бар.",
    "Әрекет журналы беттің астында, қолданба батырмаларының жанында ашылады және KillerBench осы сеанста не істегенін жазады. Оны F3 арқылы көрсетіңіз немесе жасырыңыз.",
    "Бүйірлік панельдің төменгі жағындағы батырмалар әрекет журналын, пернелер тіркесімдерін, тіл таңдағышын, тақырып таңдағышын және Қолданба параметрлерін ашады. KillerBench-те 15 тақырып пен 30 тіл бар.",
    "Есеп табылған мәселелер санынан басталады, одан кейін әр тексеруге бір жолдан берілген кесте келеді: күйі, атауы және не тапқаны. <strong>Техникалық мәліметтер</strong> қалғанын ашады:"
  ],
  "ko": [
    "홈, 12개 영역, 기록은 사이드바의 탭이며, 열린 탭은 해당 페이지와 이어집니다. 홈에는 PC 그림 위에 얼마나 검사했고 무엇을 발견했는지가 표시되며, 문제가 있는 부분을 클릭하면 KillerBench가 검사합니다. 영역 페이지에는 검사 목록이 표시되고, 여는 검사마다 옵션이 담긴 전용 탭이 생깁니다. 기록의 행은 그 자리에서 열리며 전체 보고서와 원시 출력 버튼이 있습니다. Ctrl+K는 도구, 진단 영역, 불러온 증거를 별도의 그룹으로 검색하고, Ctrl+1부터 Ctrl+3까지는 각각 홈, 현재 영역, 기록을 엽니다.",
    "KillerBench는 한 번에 한 페이지를 표시합니다. 사이드바에서 섹션을 선택하고, 도구 옵션을 설정하고, 같은 자리에서 출력을 읽습니다.",
    "출력은 도구 옵션이 있던 자리에 열립니다. F2를 누르면 표시하거나 숨깁니다. 두 가지 보기가 있습니다.",
    "활동 로그는 페이지 아래, 앱 버튼 옆에 열리며 이 세션에서 KillerBench가 수행한 작업을 기록합니다. F3을 누르면 표시하거나 숨깁니다.",
    "사이드바 하단의 버튼으로 활동 로그, 바로 가기 키, 언어 선택기, 테마 선택기, 앱 설정을 엽니다. KillerBench에는 15개의 테마와 30개의 언어가 있습니다.",
    "보고서는 발견된 문제의 수로 시작하고, 이어지는 표에는 검사마다 한 행씩 상태, 이름, 발견한 내용이 표시됩니다. <strong>기술 세부 정보</strong>를 누르면 나머지가 열립니다."
  ],
  "nb": [
    "Hjem, de tolv områdene og Historikk er faner i sidefeltet, og den åpne fanen går over i siden sin. Hjem viser hvor mye som er kontrollert og hva som ble funnet, over et bilde av en PC: Klikk på den delen som krangler, så sjekker KillerBench den. En områdeside viser kontrollene sine, og hver kontroll du åpner, får sin egen fane med alternativene sine. Radene i Historikk åpnes på stedet, med knappene Fullstendig rapport og Rå utdata. Ctrl+K søker i verktøy, diagnoseområder og innlastede bevis i egne grupper, og Ctrl+1 til Ctrl+3 åpner Hjem, gjeldende område og Historikk.",
    "KillerBench viser én side om gangen: Velg en seksjon i sidefeltet, angi verktøyets alternativer og les utdataene på samme sted.",
    "Utdataene åpnes i stedet for verktøyalternativene. F2 viser eller skjuler dem. De har to visninger.",
    "Aktivitetsloggen åpnes under siden, ved siden av appknappene, og registrerer hva KillerBench har gjort i denne økten. F3 viser eller skjuler den.",
    "Knappene nederst i sidefeltet åpner aktivitetsloggen, hurtigtastene, språkvelgeren, temavelgeren og Appinnstillinger. KillerBench har 15 temaer og 30 språk.",
    "Rapporten begynner med antallet problemer som ble funnet, og deretter en tabell med én rad for hver kontroll: statusen, navnet og hva den fant. <strong>Tekniske detaljer</strong> åpner resten:"
  ],
  "pl": [
    "Start, dwanaście obszarów i Historia to karty na pasku bocznym, a otwarta karta łączy się ze swoją stroną. Start pokazuje nad rysunkiem komputera, ile sprawdzono i co wykryto: kliknij część, która sprawia problemy, a KillerBench ją sprawdzi. Strona obszaru wyświetla listę kontroli, a każda otwarta kontrola ma własną kartę ze swoimi opcjami. Wiersze Historii rozwijają się na miejscu, z przyciskami Pełny raport i Surowe wyjście. Ctrl+K przeszukuje narzędzia, obszary diagnostyczne i wczytane dowody w osobnych grupach, a Ctrl+1, Ctrl+2 i Ctrl+3 otwierają Start, bieżący obszar i Historię.",
    "KillerBench pokazuje jedną stronę naraz: wybierz sekcję na pasku bocznym, ustaw opcje narzędzia i przeczytaj jego wyniki w tym samym miejscu.",
    "Wyniki otwierają się w miejscu opcji narzędzia. F2 je pokazuje lub ukrywa. Mają dwa widoki.",
    "Dziennik aktywności otwiera się pod stroną, obok przycisków aplikacji, i rejestruje, co KillerBench zrobił w tej sesji. F3 go pokazuje lub ukrywa.",
    "Przyciski u dołu paska bocznego otwierają dziennik aktywności, skróty klawiszowe, wybór języka, wybór motywu i Ustawienia aplikacji. KillerBench ma 15 motywów i 30 języków.",
    "Raport zaczyna się od liczby znalezionych problemów, a po niej następuje tabela z jednym wierszem dla każdej kontroli: jej stan, nazwa i to, co wykryła. <strong>Szczegóły techniczne</strong> otwierają resztę:"
  ],
  "pt": [
    "Início, as doze áreas e o Histórico são abas na barra lateral, e a aba aberta se une à sua página. O Início mostra quanto foi verificado e o que foi encontrado, acima do desenho de um PC: clique na parte que está com problema e o KillerBench a verifica. A página de uma área lista as suas verificações, e cada verificação aberta tem sua própria aba com as opções dela. As linhas do Histórico abrem no próprio lugar, com os botões Relatório completo e Saída bruta. Ctrl+K pesquisa ferramentas, áreas de diagnóstico e evidências carregadas em grupos separados, e Ctrl+1 a Ctrl+3 abrem o Início, a área atual e o Histórico.",
    "O KillerBench mostra uma página por vez: escolha uma seção na barra lateral, defina as opções da ferramenta e leia a saída no mesmo lugar.",
    "A saída abre no lugar das opções da ferramenta. Pressione F2 para mostrar ou ocultar. Ela tem duas exibições.",
    "O log de atividades abre abaixo da página, ao lado dos botões do aplicativo, e registra o que o KillerBench fez nesta sessão. Pressione F3 para mostrar ou ocultar.",
    "Os botões no rodapé da barra lateral abrem o log de atividades, os atalhos de teclado, o seletor de idioma, o seletor de tema e as Configurações do aplicativo. O KillerBench tem 15 temas e 30 idiomas.",
    "O relatório começa com o número de problemas encontrados, seguido de uma tabela com uma linha para cada verificação: o status, o nome e o que ela encontrou. <strong>Detalhes técnicos</strong> abre o restante:"
  ],
  "ru": [
    "Главная, двенадцать областей и История расположены вкладками на боковой панели, и открытая вкладка соединяется со своей страницей. На Главной над рисунком компьютера показано, сколько проверено и что найдено: нажмите на часть, которая работает со сбоями, и KillerBench её проверит. Страница области содержит список её проверок, и каждая открытая проверка получает собственную вкладку со своими параметрами. Строки Истории раскрываются на месте, с кнопками «Полный отчёт» и «Необработанный вывод». Ctrl+K ищет инструменты, диагностические области и загруженные данные в отдельных группах, а Ctrl+1, Ctrl+2 и Ctrl+3 открывают Главную, текущую область и Историю.",
    "KillerBench показывает одну страницу за раз: выберите раздел на боковой панели, задайте параметры инструмента и читайте его вывод на том же месте.",
    "Вывод открывается вместо параметров инструмента. F2 показывает или скрывает его. У него два представления.",
    "Журнал активности открывается под страницей, рядом с кнопками приложения, и фиксирует, что KillerBench сделал в этой сессии. F3 показывает или скрывает его.",
    "Кнопки внизу боковой панели открывают журнал активности, сочетания клавиш, выбор языка, выбор темы и параметры приложения. В KillerBench 15 тем и 30 языков.",
    "Отчёт начинается с числа найденных проблем, затем идёт таблица, где каждой проверке отведена одна строка: её состояние, название и что она обнаружила. Кнопка <strong>Технические подробности</strong> открывает остальное:"
  ],
  "sl": [
    "Domov, dvanajst področij in Zgodovina so zavihki v stranski vrstici, odprti zavihek pa se združi s svojo stranjo. Domov nad sliko računalnika pokaže, koliko je bilo preverjeno in kaj je bilo najdeno: kliknite del, ki nagaja, in KillerBench ga preveri. Stran področja navaja svoja preverjanja, vsako odprto preverjanje pa dobi svoj zavihek s svojimi možnostmi. Vrstice Zgodovine se odprejo na mestu, z gumboma Celotno poročilo in Neobdelani izpis. Ctrl+K išče orodja, diagnostična področja in naložene dokaze v ločenih skupinah, Ctrl+1 do Ctrl+3 pa odprejo Domov, trenutno področje in Zgodovino.",
    "KillerBench prikazuje eno stran naenkrat: v stranski vrstici izberite razdelek, nastavite možnosti orodja in na istem mestu preberite njegov izpis.",
    "Izpis se odpre namesto možnosti orodja. F2 ga pokaže ali skrije. Ima dva pogleda.",
    "Dnevnik dejavnosti se odpre pod stranjo, ob gumbih aplikacije, in beleži, kaj je KillerBench naredil v tej seji. F3 ga pokaže ali skrije.",
    "Gumbi na dnu stranske vrstice odprejo dnevnik dejavnosti, bližnjice na tipkovnici, izbirnik jezika, izbirnik teme in Nastavitve aplikacije. KillerBench ima 15 tem in 30 jezikov.",
    "Poročilo se začne s številom najdenih težav, sledi pa preglednica z eno vrstico za vsako preverjanje: njegovo stanje, ime in kaj je našlo. <strong>Tehnične podrobnosti</strong> odprejo preostanek:"
  ],
  "sv": [
    "Hem, de tolv områdena och Historik är flikar i sidofältet, och den öppna fliken går ihop med sin sida. Hem visar hur mycket som har kontrollerats och vad som hittades, ovanför en bild av en dator: klicka på den del som krånglar, så kontrollerar KillerBench den. En områdessida listar sina kontroller, och varje kontroll du öppnar får en egen flik med sina alternativ. Rader i Historik öppnas på plats, med knapparna Fullständig rapport och Rå utdata. Ctrl+K söker i verktyg, diagnostikområden och inlästa bevis i separata grupper, och Ctrl+1 till Ctrl+3 öppnar Hem, aktuellt område och Historik.",
    "KillerBench visar en sida i taget: välj ett avsnitt i sidofältet, ställ in verktygets alternativ och läs dess utdata på samma plats.",
    "Utdata öppnas i stället för verktygets alternativ. Tryck på F2 för att visa eller dölja dem. De har två vyer.",
    "Aktivitetsloggen öppnas under sidan, bredvid appknapparna, och registrerar vad KillerBench har gjort under den här sessionen. Tryck på F3 för att visa eller dölja den.",
    "Knapparna längst ned i sidofältet öppnar aktivitetsloggen, kortkommandona, språkväljaren, temaväljaren och Appinställningar. KillerBench har 15 teman och 30 språk.",
    "Rapporten börjar med antalet problem som hittades, följt av en tabell med en rad för varje kontroll: dess status, namn och vad den hittade. <strong>Tekniska detaljer</strong> öppnar resten:"
  ],
  "tr": [
    "Ana sayfa, on iki alan ve Geçmiş kenar çubuğundaki sekmelerdir ve açık olan sekme kendi sayfasıyla birleşir. Ana sayfa, bir bilgisayar resminin üstünde ne kadarının denetlendiğini ve ne bulunduğunu gösterir: Sorun çıkaran parçaya tıklayın, KillerBench onu denetlesin. Bir alan sayfası denetimlerini listeler ve açtığınız her denetim, seçenekleriyle birlikte kendi sekmesinde görünür. Geçmiş satırları Tam rapor ve Ham çıktı düğmeleriyle yerinde açılır. Ctrl+K araçları, tanılama alanlarını ve yüklenen kanıtları ayrı gruplarda arar; Ctrl+1 ile Ctrl+3 ise Ana sayfayı, geçerli alanı ve Geçmiş'i açar.",
    "KillerBench her seferinde tek bir sayfa gösterir: Kenar çubuğundan bir bölüm seçin, aracın seçeneklerini ayarlayın ve çıktısını aynı yerde okuyun.",
    "Çıktı, araç seçeneklerinin yerinde açılır. F2 ile gösterin veya gizleyin. İki görünümü vardır.",
    "Etkinlik günlüğü sayfanın altında, uygulama düğmelerinin yanında açılır ve KillerBench'in bu oturumda yaptıklarını kaydeder. F3 ile gösterin veya gizleyin.",
    "Kenar çubuğunun altındaki düğmeler etkinlik günlüğünü, klavye kısayollarını, dil seçiciyi, tema seçiciyi ve Uygulama Ayarları'nı açar. KillerBench'te 15 tema ve 30 dil vardır.",
    "Rapor, bulunan sorunların sayısıyla başlar; ardından her denetim için bir satır içeren tablo gelir: denetimin durumu, adı ve ne bulduğu. <strong>Teknik ayrıntılar</strong> geri kalanını açar:"
  ],
  "uk": [
    "Головна, дванадцять областей та Історія розташовані вкладками на бічній панелі, і відкрита вкладка з'єднується зі своєю сторінкою. На Головній над малюнком комп'ютера показано, скільки перевірено і що знайдено: натисніть на частину, яка працює зі збоями, і KillerBench її перевірить. Сторінка області містить список її перевірок, і кожна відкрита перевірка отримує власну вкладку зі своїми параметрами. Рядки Історії розгортаються на місці, з кнопками «Повний звіт» і «Вихідні дані». Ctrl+K шукає інструменти, діагностичні області та завантажені дані в окремих групах, а Ctrl+1, Ctrl+2 та Ctrl+3 відкривають Головну, поточну область та Історію.",
    "KillerBench показує одну сторінку за раз: виберіть розділ на бічній панелі, задайте параметри інструмента й читайте його вивід на тому самому місці.",
    "Вивід відкривається замість параметрів інструмента. F2 показує або приховує його. Він має два подання.",
    "Журнал дій відкривається під сторінкою, поруч із кнопками застосунку, і фіксує, що KillerBench зробив у цьому сеансі. F3 показує або приховує його.",
    "Кнопки внизу бічної панелі відкривають журнал дій, сполучення клавіш, вибір мови, вибір теми та параметри застосунку. У KillerBench 15 тем і 30 мов.",
    "Звіт починається з кількості знайдених проблем, далі йде таблиця, де кожній перевірці відведено один рядок: її стан, назва і що вона виявила. Кнопка <strong>Технічні подробиці</strong> відкриває решту:"
  ],
  "ur": [
    "ہوم، بارہ حصے اور تاریخ سائیڈ بار کے ٹیب ہیں، اور کھلا ٹیب اپنے صفحے سے جڑا رہتا ہے۔ ہوم ایک پی سی کی تصویر کے اوپر دکھاتا ہے کہ کتنی جانچ ہوئی اور کیا ملا: جو حصہ خراب کام کر رہا ہو اس پر کلک کریں، اور KillerBench اسے جانچتا ہے۔ کسی حصے کا صفحہ اپنی جانچوں کی فہرست دکھاتا ہے، اور ہر کھولی گئی جانچ اپنے اختیارات کے ساتھ اپنا الگ ٹیب پاتی ہے۔ تاریخ کی قطاریں اسی جگہ کھلتی ہیں، جن میں مکمل رپورٹ اور خام آؤٹ پٹ کے بٹن ہوتے ہیں۔ Ctrl+K ٹولز، تشخیصی حصوں اور لوڈ کیے گئے شواہد میں الگ الگ گروپوں میں تلاش کرتا ہے، اور Ctrl+1 تا Ctrl+3 ہوم، موجودہ حصہ اور تاریخ کھولتے ہیں۔",
    "KillerBench ایک وقت میں ایک صفحہ دکھاتا ہے: سائیڈ بار میں سیکشن چنیں، ٹول کے اختیارات ترتیب دیں، اور اس کا آؤٹ پٹ اسی جگہ پڑھیں۔",
    "آؤٹ پٹ ٹول کے اختیارات کی جگہ کھلتا ہے۔ اسے دکھانے یا چھپانے کے لیے F2 دبائیں۔ اس کے دو منظر ہیں۔",
    "سرگرمی لاگ صفحے کے نیچے، ایپ کے بٹنوں کے ساتھ کھلتا ہے اور ریکارڈ کرتا ہے کہ KillerBench نے اس سیشن میں کیا کیا۔ اسے دکھانے یا چھپانے کے لیے F3 دبائیں۔",
    "سائیڈ بار کے نچلے حصے کے بٹن سرگرمی لاگ، کی بورڈ شارٹ کٹس، زبان کا انتخاب کنندہ، تھیم کا انتخاب کنندہ اور ایپ کی ترتیبات کھولتے ہیں۔ KillerBench میں 15 تھیمز اور 30 زبانیں ہیں۔",
    "رپورٹ ملنے والے مسائل کی تعداد سے شروع ہوتی ہے، پھر ایک جدول آتا ہے جس میں ہر جانچ کی ایک قطار ہوتی ہے: اس کی حالت، اس کا نام اور اسے کیا ملا۔ <strong>تکنیکی تفصیلات</strong> باقی حصہ کھولتا ہے:"
  ],
  "vi": [
    "Trang chủ, mười hai khu vực và Lịch sử là các thẻ trên thanh bên, và thẻ đang mở nối liền với trang của nó. Trang chủ cho biết đã kiểm tra được bao nhiêu và tìm thấy gì, phía trên hình vẽ một chiếc PC: nhấp vào bộ phận đang gặp trục trặc, KillerBench sẽ kiểm tra nó. Trang khu vực liệt kê các bước kiểm tra, và mỗi bước kiểm tra bạn mở có một thẻ riêng với các tùy chọn của nó. Các hàng Lịch sử mở ra tại chỗ, kèm nút Báo cáo đầy đủ và Đầu ra thô. Ctrl+K tìm công cụ, khu vực chẩn đoán và bằng chứng đã tải theo các nhóm riêng, còn Ctrl+1 đến Ctrl+3 mở Trang chủ, khu vực hiện tại và Lịch sử.",
    "KillerBench hiển thị mỗi lần một trang: chọn một mục trên thanh bên, đặt tùy chọn của công cụ và đọc đầu ra ở cùng chỗ đó.",
    "Đầu ra mở ra thay cho các tùy chọn của công cụ. Nhấn F2 để hiện hoặc ẩn. Đầu ra có hai chế độ xem.",
    "Nhật ký hoạt động mở bên dưới trang, cạnh các nút của ứng dụng, và ghi lại những gì KillerBench đã làm trong phiên này. Nhấn F3 để hiện hoặc ẩn.",
    "Các nút ở cuối thanh bên mở nhật ký hoạt động, phím tắt, bộ chọn ngôn ngữ, bộ chọn giao diện và Cài đặt ứng dụng. KillerBench có 15 giao diện và 30 ngôn ngữ.",
    "Báo cáo bắt đầu bằng số vấn đề tìm thấy, tiếp theo là bảng có một hàng cho mỗi bước kiểm tra: trạng thái, tên và những gì tìm thấy. <strong>Chi tiết kỹ thuật</strong> mở phần còn lại:"
  ],
  "zh-cn": [
    "主页、十二个区域和历史记录都是侧边栏中的标签页，打开的标签页与它的页面连成一体。主页在一张电脑图上方显示已检查多少以及发现了什么：点击出问题的部件，KillerBench 就会检查它。区域页面列出该区域的检查，每个打开的检查都有自己的标签页，其中包含它的选项。历史记录的行会就地展开，并提供“完整报告”和“原始输出”按钮。Ctrl+K 会分组搜索工具、诊断区域和已加载的证据，Ctrl+1 至 Ctrl+3 分别打开主页、当前区域和历史记录。",
    "KillerBench 每次显示一个页面：在侧边栏选择分区，设置工具选项，然后在同一位置阅读它的输出。",
    "输出会在工具选项的位置打开。按 F2 显示或隐藏。它有两种视图。",
    "活动日志在页面下方、应用按钮旁边打开，记录 KillerBench 在本次会话中执行的操作。按 F3 显示或隐藏。",
    "侧边栏底部的按钮可打开活动日志、键盘快捷键、语言选择器、主题选择器和应用设置。KillerBench 提供 15 种主题和 30 种语言。",
    "报告开头显示发现的问题数量，接着是一张表格，每项检查占一行：状态、名称和发现的内容。<strong>技术细节</strong> 会打开其余部分："
  ],
  "zh": [
    "首頁、十二個區域和歷程記錄都是側邊欄中的分頁，開啟的分頁與它的頁面連成一體。首頁在一張電腦圖上方顯示已檢查多少以及發現了什麼：點擊出問題的部件，KillerBench 就會檢查它。區域頁面列出該區域的檢查，每個開啟的檢查都有自己的分頁，其中包含它的選項。歷程記錄的列會就地展開，並提供「完整報告」和「原始輸出」按鈕。Ctrl+K 會分組搜尋工具、診斷區域和已載入的證據，Ctrl+1 至 Ctrl+3 分別開啟首頁、目前區域和歷程記錄。",
    "KillerBench 每次顯示一個頁面：在側邊欄選擇區段，設定工具選項，然後在同一位置閱讀它的輸出。",
    "輸出會在工具選項的位置開啟。按 F2 顯示或隱藏。它有兩種檢視。",
    "活動記錄在頁面下方、應用程式按鈕旁邊開啟，記下 KillerBench 在本次工作階段中執行的操作。按 F3 顯示或隱藏。",
    "側邊欄底部的按鈕可開啟活動記錄、鍵盤快捷鍵、語言選擇器、主題選擇器和應用程式設定。KillerBench 提供 15 種主題和 30 種語言。",
    "報告開頭顯示發現的問題數量，接著是一張表格，每項檢查佔一列：狀態、名稱和發現的內容。<strong>技術細節</strong> 會開啟其餘部分："
  ]
  });

  add(["win_problems", "win_repairs", "win_open"], {
  "ar": [
    "يعثر البحث أيضًا على المشكلات اليومية، مثل طابعة غير متصلة أو شبكة Wi-Fi تنقطع باستمرار. اكتب ما المشكلة وافتح النتيجة في علامة تبويب خاصة بها. هناك يكتفي KillerBench بالنظر: يعرض ما فحصه، ويذكر السبب عندما يجده، ويقترح الإصلاح المناسب.",
    "تعرض صفحة المجال إصلاحاتها أسفل فحوصاتها. وهي للأشياء التي ليس لها فحص خاص بها، مثل إفراغ قائمة انتظار الطباعة بالكامل أو إعطاء محرك أقراص حرفه. ينظر الإصلاح أولًا، ويقول ما الذي سيغيّره، ولا يغيّره إلا بعد أن تضغط <strong>إصلاح الآن</strong>.",
    "الإصلاح الذي انقطع أو ينتظر إعادة التشغيل يظهر في أعلى المحفوظات تحت <strong>إصلاحات غير مكتملة</strong>. ينظر <strong>فحص مرة أخرى</strong> إليه من دون إصلاح أي شيء. ويسمح <strong>إغلاق السجل</strong> بتشغيل الإصلاح نفسه مرة أخرى."
  ],
  "bn": [
    "অনুসন্ধান দৈনন্দিন সমস্যাও খুঁজে পায়, যেমন অফলাইন প্রিন্টার বা বারবার কেটে যাওয়া Wi-Fi। কী সমস্যা তা টাইপ করুন এবং মিলটি তার নিজস্ব ট্যাবে খুলুন। KillerBench সেখানে শুধু দেখে: কী পরীক্ষা করেছে তার তালিকা দেয়, কারণ পেলে তা জানায়, এবং মানানসই মেরামতের প্রস্তাব দেয়।",
    "এলাকার পাতায় পরীক্ষাগুলোর নিচে তার মেরামতগুলো থাকে। যেসব কাজের নিজস্ব পরীক্ষা নেই সেগুলো তাদের জন্য, যেমন পুরো প্রিন্ট সারি খালি করা বা একটি ড্রাইভকে তার অক্ষর দেওয়া। মেরামত আগে দেখে, কী বদলাবে তা বলে, এবং আপনি <strong>এখনই ঠিক করুন</strong> চাপার পরেই তা বদলায়।",
    "যে মেরামত মাঝপথে থেমে গেছে বা পুনরায় চালুর অপেক্ষায় আছে, তা ইতিহাসের উপরে <strong>অসমাপ্ত মেরামত</strong> শিরোনামের নিচে থাকে। <strong>আবার পরীক্ষা করুন</strong> কিছু মেরামত না করেই সেটি দেখে। <strong>রেকর্ড বন্ধ করুন</strong> একই মেরামত আবার চলতে দেয়।"
  ],
  "cs": [
    "Hledání najde i každodenní problémy, například tiskárnu, která je offline, nebo Wi-Fi, která stále vypadává. Napište, co nefunguje, a otevřete výsledek na vlastní kartě. KillerBench se tam jen dívá: vypíše, co zkontroloval, pojmenuje příčinu, když ji najde, a nabídne vhodnou opravu.",
    "Stránka oblasti má pod kontrolami své opravy. Jsou pro věci, které nemají vlastní kontrolu, například vyprázdnění celé tiskové fronty nebo přidělení písmene jednotce. Oprava se nejdřív podívá, řekne, co by změnila, a změní to, až když stisknete <strong>Opravit teď</strong>.",
    "Oprava, která byla přerušena nebo čeká na restart, stojí nahoře v Historii pod nadpisem <strong>Nedokončené opravy</strong>. <strong>Zkontrolovat znovu</strong> se na ni podívá, aniž by něco opravilo. <strong>Uzavřít záznam</strong> umožní spustit stejnou opravu znovu."
  ],
  "de": [
    "Die Suche findet auch alltägliche Probleme, etwa einen Drucker, der offline ist, oder WLAN, das immer wieder abbricht. Geben Sie ein, was nicht geht, und öffnen Sie den Treffer in seinem eigenen Tab. KillerBench sieht dort nur nach: Es listet auf, was es geprüft hat, nennt die Ursache, wenn es eine findet, und bietet die passende Reparatur an.",
    "Eine Bereichsseite zeigt unter ihren Prüfungen ihre Reparaturen. Sie sind für Dinge, die keine eigene Prüfung haben, etwa die ganze Druckwarteschlange zu leeren oder einem Laufwerk seinen Buchstaben zu geben. Eine Reparatur sieht zuerst nach, sagt, was sie ändern würde, und ändert es erst, wenn Sie <strong>Jetzt beheben</strong> drücken.",
    "Eine Reparatur, die unterbrochen wurde oder auf einen Neustart wartet, steht oben im Verlauf unter <strong>Offene Reparaturen</strong>. <strong>Erneut prüfen</strong> sieht nach, ohne etwas zu reparieren. Mit <strong>Eintrag schließen</strong> kann dieselbe Reparatur wieder laufen."
  ],
  "es": [
    "La búsqueda también encuentra problemas cotidianos, como una impresora sin conexión o una red Wi-Fi que se corta. Escribe qué falla y abre el resultado en su propia pestaña. Allí KillerBench solo mira: enumera lo que comprobó, nombra la causa cuando la encuentra y ofrece la reparación adecuada.",
    "La página de un área muestra sus reparaciones debajo de sus comprobaciones. Son para cosas que no tienen una comprobación propia, como vaciar toda la cola de impresión o asignar su letra a una unidad. Una reparación primero mira, dice qué cambiaría y solo lo cambia cuando pulsas <strong>Arreglar ahora</strong>.",
    "Una reparación que se interrumpió o que espera un reinicio aparece arriba en Historial, bajo <strong>Reparaciones sin terminar</strong>. <strong>Comprobar de nuevo</strong> la mira sin reparar nada. <strong>Cerrar el registro</strong> permite volver a ejecutar la misma reparación."
  ],
  "fa": [
    "جست‌وجو مشکل‌های روزمره را هم پیدا می‌کند، مانند چاپگری که آفلاین است یا Wi-Fi که مدام قطع می‌شود. بنویسید چه چیزی خراب است و نتیجه را در زبانهٔ خودش باز کنید. KillerBench آنجا فقط نگاه می‌کند: آنچه را بررسی کرده فهرست می‌کند، اگر علت را پیدا کند نام می‌برد و تعمیر مناسب را پیشنهاد می‌دهد.",
    "صفحهٔ هر حوزه تعمیرهایش را زیر بررسی‌هایش نشان می‌دهد. آن‌ها برای کارهایی هستند که بررسی جداگانه ندارند، مانند خالی کردن کل صف چاپ یا دادن حرف به یک درایو. تعمیر اول نگاه می‌کند، می‌گوید چه چیزی را تغییر می‌دهد و فقط وقتی <strong>اکنون رفع شود</strong> را بزنید آن را تغییر می‌دهد.",
    "تعمیری که نیمه‌کاره مانده یا منتظر راه‌اندازی مجدد است، بالای تاریخچه زیر <strong>تعمیرهای ناتمام</strong> می‌آید. <strong>بررسی دوباره</strong> بدون تعمیر چیزی به آن نگاه می‌کند. <strong>بستن سابقه</strong> اجازه می‌دهد همان تعمیر دوباره اجرا شود."
  ],
  "fr": [
    "La recherche trouve aussi les problèmes du quotidien, comme une imprimante hors ligne ou un Wi-Fi qui coupe sans cesse. Tapez ce qui ne va pas et ouvrez le résultat dans son propre onglet. KillerBench ne fait qu’y regarder : il liste ce qu’il a vérifié, nomme la cause quand il la trouve et propose la réparation adaptée.",
    "La page d’un domaine affiche ses réparations sous ses vérifications. Elles servent à ce qui n’a pas de vérification propre, comme vider toute la file d’impression ou donner sa lettre à un lecteur. Une réparation regarde d’abord, dit ce qu’elle changerait et ne le change qu’après un clic sur <strong>Corriger maintenant</strong>.",
    "Une réparation interrompue, ou qui attend un redémarrage, se trouve en haut de l’historique sous <strong>Réparations inachevées</strong>. <strong>Vérifier à nouveau</strong> la regarde sans rien réparer. <strong>Fermer la fiche</strong> permet de relancer la même réparation."
  ],
  "he": [
    "החיפוש מוצא גם בעיות יומיומיות, כמו מדפסת לא מקוונת או Wi-Fi שמתנתק שוב ושוב. יש להקליד מה לא עובד ולפתוח את התוצאה בכרטיסייה משלה. שם KillerBench רק מסתכל: הוא מפרט מה בדק, מציין את הסיבה כשהוא מוצא אותה ומציע את התיקון המתאים.",
    "דף של תחום מציג את התיקונים שלו מתחת לבדיקות שלו. הם מיועדים לדברים שאין להם בדיקה משלהם, כמו ריקון כל תור ההדפסה או מתן אות לכונן. תיקון קודם כול מסתכל, אומר מה הוא ישנה ומשנה רק אחרי לחיצה על <strong>לתקן עכשיו</strong>.",
    "תיקון שנקטע, או שממתין להפעלה מחדש, מופיע בראש ההיסטוריה תחת <strong>תיקונים שלא הסתיימו</strong>. <strong>בדיקה חוזרת</strong> מסתכלת עליו בלי לתקן דבר. <strong>סגירת הרשומה</strong> מאפשרת לאותו תיקון לפעול שוב."
  ],
  "hi": [
    "खोज रोज़मर्रा की समस्याएँ भी ढूँढती है, जैसे ऑफ़लाइन प्रिंटर या बार-बार कटने वाला Wi-Fi। लिखें कि क्या गड़बड़ है और नतीजे को उसके अपने टैब में खोलें। KillerBench वहाँ केवल देखता है: उसने क्या जाँचा इसकी सूची देता है, कारण मिलने पर उसे बताता है और उपयुक्त मरम्मत की पेशकश करता है।",
    "क्षेत्र का पेज अपनी जाँचों के नीचे अपनी मरम्मतें दिखाता है। ये उन चीज़ों के लिए हैं जिनकी अपनी कोई जाँच नहीं है, जैसे पूरी प्रिंट कतार खाली करना या किसी ड्राइव को उसका अक्षर देना। मरम्मत पहले देखती है, बताती है कि वह क्या बदलेगी, और <strong>अभी ठीक करें</strong> दबाने के बाद ही उसे बदलती है।",
    "जो मरम्मत बीच में रुक गई या पुनः आरंभ की प्रतीक्षा में है, वह इतिहास में सबसे ऊपर <strong>अधूरी मरम्मतें</strong> के नीचे रहती है। <strong>फिर से जाँचें</strong> कुछ भी मरम्मत किए बिना उसे देखता है। <strong>रिकॉर्ड बंद करें</strong> उसी मरम्मत को दोबारा चलने देता है।"
  ],
  "hu": [
    "A keresés a mindennapi hibákat is megtalálja, például az offline nyomtatót vagy a folyton megszakadó Wi-Fi-t. Írja be, mi a baj, és nyissa meg a találatot a saját lapján. A KillerBench ott csak megnézi: felsorolja, mit ellenőrzött, megnevezi az okot, ha megtalálja, és felajánlja a megfelelő javítást.",
    "A területek oldala az ellenőrzések alatt sorolja fel a javításokat. Ezek olyan dolgokhoz valók, amelyeknek nincs saját ellenőrzésük, például a teljes nyomtatási sor kiürítéséhez vagy egy meghajtó betűjelének megadásához. A javítás először megnézi a helyzetet, megmondja, mit változtatna meg, és csak a <strong>Javítás most</strong> megnyomása után változtatja meg.",
    "A megszakadt vagy újraindításra váró javítás az Előzmények tetején áll, a <strong>Befejezetlen javítások</strong> alatt. Az <strong>Újraellenőrzés</strong> megnézi, de semmit sem javít. A <strong>Bejegyzés lezárása</strong> után ugyanaz a javítás újra futhat."
  ],
  "id": [
    "Pencarian juga menemukan masalah sehari-hari, seperti printer yang offline atau Wi-Fi yang terus terputus. Ketik apa yang bermasalah dan buka hasilnya di tabnya sendiri. Di sana KillerBench hanya melihat: ia mencantumkan apa yang diperiksa, menyebutkan penyebabnya jika ditemukan, dan menawarkan perbaikan yang cocok.",
    "Halaman area menampilkan perbaikannya di bawah pemeriksaannya. Perbaikan itu untuk hal yang tidak punya pemeriksaan sendiri, seperti mengosongkan seluruh antrean cetak atau memberi huruf pada sebuah drive. Perbaikan melihat lebih dulu, menyebutkan apa yang akan diubah, dan baru mengubahnya setelah Anda menekan <strong>Perbaiki sekarang</strong>.",
    "Perbaikan yang terputus, atau yang menunggu mulai ulang, ada di bagian atas Riwayat di bawah <strong>Perbaikan yang belum selesai</strong>. <strong>Periksa lagi</strong> melihatnya tanpa memperbaiki apa pun. <strong>Tutup catatan</strong> membuat perbaikan yang sama bisa berjalan lagi."
  ],
  "it": [
    "La ricerca trova anche i problemi di tutti i giorni, come una stampante offline o un Wi-Fi che cade di continuo. Scrivi che cosa non va e apri il risultato nella sua scheda. Lì KillerBench si limita a guardare: elenca ciò che ha controllato, indica la causa quando la trova e propone la riparazione adatta.",
    "La pagina di un’area elenca le sue riparazioni sotto i controlli. Servono per ciò che non ha un controllo proprio, come svuotare tutta la coda di stampa o dare la lettera a un’unità. Una riparazione prima guarda, dice che cosa cambierebbe e lo cambia solo dopo che premi <strong>Risolvi ora</strong>.",
    "Una riparazione interrotta, o in attesa di un riavvio, si trova in cima alla Cronologia sotto <strong>Riparazioni in sospeso</strong>. <strong>Controlla di nuovo</strong> la guarda senza riparare nulla. <strong>Chiudi la scheda</strong> permette di eseguire di nuovo la stessa riparazione."
  ],
  "ja": [
    "検索では、オフラインのプリンターや頻繁に切れる Wi-Fi など、日常的な問題も見つかります。困っていることを入力し、結果を専用のタブで開いてください。KillerBench はそこでは調べるだけです。チェックした内容を一覧にし、原因が見つかれば示し、合う修復を提案します。",
    "領域のページでは、チェックの下に修復が並びます。印刷キューをすべて空にする、ドライブに文字を割り当てるなど、専用のチェックがない作業のためのものです。修復はまず状態を調べ、何を変更するかを示し、<strong>今すぐ修正</strong>を押した後にだけ変更します。",
    "途中で止まった修復や再起動を待っている修復は、履歴の一番上の<strong>未完了の修復</strong>に表示されます。<strong>もう一度チェック</strong>は、何も修復せずに状態を調べます。<strong>記録を閉じる</strong>と、同じ修復をもう一度実行できます。"
  ],
  "kk": [
    "Іздеу күнделікті ақауларды да табады, мысалы желіден тыс принтерді немесе үзіле беретін Wi-Fi желісін. Ненің дұрыс еместігін жазып, нәтижені өз қойындысында ашыңыз. KillerBench онда тек қарайды: нені тексергенін тізіп шығады, себебін тапса атайды және сәйкес жөндеуді ұсынады.",
    "Сала беті тексерулерінің астында жөндеулерін көрсетеді. Олар өз тексеруі жоқ нәрселерге арналған, мысалы бүкіл басып шығару кезегін босату немесе дискіге әріп беру. Жөндеу алдымен қарайды, нені өзгертетінін айтады және сіз <strong>Қазір түзету</strong> пәрменін басқаннан кейін ғана өзгертеді.",
    "Үзіліп қалған немесе қайта іске қосуды күтіп тұрған жөндеу «Тарих» бөлімінің жоғарғы жағында, <strong>Аяқталмаған жөндеулер</strong> астында тұрады. <strong>Қайта тексеру</strong> оны ештеңе жөндемей қарайды. <strong>Жазбаны жабу</strong> дәл сол жөндеуді қайта іске қосуға мүмкіндік береді."
  ],
  "ko": [
    "검색은 오프라인 프린터나 자꾸 끊기는 Wi-Fi 같은 일상적인 문제도 찾습니다. 무엇이 문제인지 입력하고 결과를 별도 탭에서 여세요. KillerBench는 그곳에서 살펴보기만 합니다. 검사한 항목을 나열하고, 원인을 찾으면 알려 주고, 알맞은 복구를 제안합니다.",
    "영역 페이지에는 검사 아래에 복구가 나열됩니다. 인쇄 대기열을 모두 비우거나 드라이브에 문자를 지정하는 것처럼 전용 검사가 없는 작업을 위한 것입니다. 복구는 먼저 살펴보고, 무엇을 바꿀지 알려 주며, <strong>지금 해결</strong>을 누른 뒤에만 바꿉니다.",
    "중간에 끊겼거나 다시 시작을 기다리는 복구는 기록 맨 위의 <strong>끝나지 않은 복구</strong>에 표시됩니다. <strong>다시 검사</strong>는 아무것도 복구하지 않고 살펴봅니다. <strong>기록 닫기</strong>를 누르면 같은 복구를 다시 실행할 수 있습니다."
  ],
  "nb": [
    "Søket finner også hverdagsproblemer, som en skriver som er frakoblet, eller Wi-Fi som stadig faller ut. Skriv hva som er galt, og åpne treffet i sin egen fane. KillerBench bare ser etter der: Det lister opp hva det sjekket, oppgir årsaken når den finnes, og tilbyr reparasjonen som passer.",
    "En områdeside viser reparasjonene under kontrollene. De er for ting som ikke har en egen kontroll, som å tømme hele utskriftskøen eller gi en stasjon bokstaven sin. En reparasjon ser etter først, sier hva den ville endret, og endrer det først når du trykker <strong>Fiks nå</strong>.",
    "En reparasjon som ble avbrutt, eller som venter på en omstart, står øverst i Historikk under <strong>Uferdige reparasjoner</strong>. <strong>Sjekk igjen</strong> ser på den uten å reparere noe. <strong>Lukk oppføringen</strong> lar den samme reparasjonen kjøre igjen."
  ],
  "pl": [
    "Wyszukiwanie znajduje też codzienne problemy, takie jak drukarka w trybie offline albo ciągle zrywające się Wi-Fi. Wpisz, co nie działa, i otwórz wynik na osobnej karcie. KillerBench tylko tam patrzy: wymienia, co sprawdził, podaje przyczynę, gdy ją znajdzie, i proponuje pasującą naprawę.",
    "Strona obszaru pokazuje naprawy pod kontrolami. Są przeznaczone do rzeczy, które nie mają własnej kontroli, takich jak opróżnienie całej kolejki wydruku albo nadanie dyskowi litery. Naprawa najpierw sprawdza, mówi, co by zmieniła, i zmienia to dopiero po naciśnięciu <strong>Napraw teraz</strong>.",
    "Naprawa, która została przerwana lub czeka na ponowne uruchomienie, znajduje się na górze Historii pod nagłówkiem <strong>Niedokończone naprawy</strong>. <strong>Sprawdź ponownie</strong> ogląda ją, niczego nie naprawiając. <strong>Zamknij wpis</strong> pozwala uruchomić tę samą naprawę ponownie."
  ],
  "pt": [
    "A busca também encontra problemas do dia a dia, como uma impressora offline ou um Wi-Fi que vive caindo. Digite o que está errado e abra o resultado em sua própria guia. Ali o KillerBench só olha: lista o que verificou, diz a causa quando a encontra e oferece o reparo adequado.",
    "A página de uma área lista os reparos abaixo das verificações. Eles servem para o que não tem uma verificação própria, como esvaziar toda a fila de impressão ou dar a letra a uma unidade. Um reparo olha primeiro, diz o que mudaria e só muda depois que você clica em <strong>Corrigir agora</strong>.",
    "Um reparo que foi interrompido, ou que espera uma reinicialização, fica no topo do Histórico em <strong>Reparos inacabados</strong>. <strong>Verificar de novo</strong> olha para ele sem reparar nada. <strong>Fechar o registro</strong> permite executar o mesmo reparo outra vez."
  ],
  "ru": [
    "Поиск находит и повседневные проблемы, например принтер не в сети или постоянно обрывающийся Wi-Fi. Введите, что не так, и откройте результат в отдельной вкладке. Там KillerBench только смотрит: перечисляет, что проверил, называет причину, если находит ее, и предлагает подходящее исправление.",
    "На странице области под проверками перечислены ее исправления. Они нужны для того, у чего нет своей проверки, например чтобы очистить всю очередь печати или назначить диску букву. Исправление сначала смотрит, говорит, что оно изменит, и меняет это только после нажатия <strong>Исправить сейчас</strong>.",
    "Исправление, которое было прервано или ждет перезагрузки, стоит вверху раздела «История» под заголовком <strong>Незавершенные исправления</strong>. <strong>Проверить снова</strong> смотрит на него, ничего не исправляя. <strong>Закрыть запись</strong> позволяет снова запустить то же исправление."
  ],
  "sl": [
    "Iskanje najde tudi vsakdanje težave, na primer tiskalnik brez povezave ali Wi-Fi, ki se stalno prekinja. Vpišite, kaj je narobe, in odprite zadetek na svojem zavihku. KillerBench tam samo pogleda: našteje, kaj je preveril, pove vzrok, če ga najde, in ponudi ustrezno popravilo.",
    "Stran področja pod preverjanji našteje svoja popravila. Namenjena so stvarem, ki nimajo svojega preverjanja, na primer praznjenju celotne tiskalne vrste ali dodelitvi črke pogonu. Popravilo najprej pogleda, pove, kaj bi spremenilo, in to spremeni šele, ko pritisnete <strong>Popravi zdaj</strong>.",
    "Popravilo, ki je bilo prekinjeno ali čaka na vnovični zagon, stoji na vrhu Zgodovine pod naslovom <strong>Nedokončana popravila</strong>. <strong>Preveri znova</strong> ga pogleda, ne da bi kaj popravilo. <strong>Zapri zapis</strong> omogoči, da se isto popravilo znova zažene."
  ],
  "sv": [
    "Sökningen hittar även vardagliga problem, som en skrivare som är offline eller Wi-Fi som ständigt bryts. Skriv vad som är fel och öppna träffen på en egen flik. KillerBench tittar bara där: det listar vad det kontrollerade, anger orsaken när den hittas och erbjuder den reparation som passar.",
    "En områdessida visar sina reparationer under kontrollerna. De är till för sådant som inte har någon egen kontroll, som att tömma hela utskriftskön eller ge en enhet dess bokstav. En reparation tittar först, säger vad den skulle ändra och ändrar det först när du trycker på <strong>Åtgärda nu</strong>.",
    "En reparation som avbröts, eller som väntar på en omstart, står överst i Historik under <strong>Oavslutade reparationer</strong>. <strong>Kontrollera igen</strong> tittar på den utan att reparera något. <strong>Stäng posten</strong> gör att samma reparation kan köras igen."
  ],
  "tr": [
    "Arama, çevrimdışı bir yazıcı ya da sürekli kopan Wi-Fi gibi günlük sorunları da bulur. Neyin yanlış olduğunu yazın ve sonucu kendi sekmesinde açın. KillerBench orada yalnızca bakar: neleri kontrol ettiğini listeler, nedeni bulursa söyler ve uygun onarımı önerir.",
    "Bir alan sayfası, onarımlarını kontrollerinin altında listeler. Bunlar, tüm yazdırma kuyruğunu boşaltmak ya da bir sürücüye harf vermek gibi kendi kontrolü olmayan işler içindir. Onarım önce bakar, neyi değiştireceğini söyler ve ancak <strong>Şimdi düzelt</strong> düğmesine bastıktan sonra değiştirir.",
    "Yarıda kesilen veya yeniden başlatma bekleyen bir onarım, Geçmiş'in en üstünde <strong>Tamamlanmamış onarımlar</strong> altında durur. <strong>Tekrar kontrol et</strong> hiçbir şeyi onarmadan ona bakar. <strong>Kaydı kapat</strong> aynı onarımın yeniden çalışmasını sağlar."
  ],
  "uk": [
    "Пошук знаходить і повсякденні проблеми, наприклад принтер не в мережі або Wi-Fi, що постійно обривається. Введіть, що не так, і відкрийте результат в окремій вкладці. Там KillerBench лише дивиться: перелічує, що перевірив, називає причину, якщо знаходить її, і пропонує відповідне виправлення.",
    "На сторінці області під перевірками перелічено її виправлення. Вони потрібні для того, що не має власної перевірки, наприклад щоб очистити всю чергу друку або призначити диску літеру. Виправлення спочатку дивиться, каже, що воно змінить, і змінює це лише після натискання <strong>Виправити зараз</strong>.",
    "Виправлення, яке було перервано або чекає на перезапуск, стоїть угорі розділу «Історія» під заголовком <strong>Незавершені виправлення</strong>. <strong>Перевірити знову</strong> дивиться на нього, нічого не виправляючи. <strong>Закрити запис</strong> дає змогу знову запустити те саме виправлення."
  ],
  "ur": [
    "تلاش روزمرہ کے مسائل بھی ڈھونڈتی ہے، جیسے آف لائن پرنٹر یا بار بار کٹنے والا Wi-Fi۔ لکھیں کہ کیا خرابی ہے اور نتیجہ اس کے اپنے ٹیب میں کھولیں۔ KillerBench وہاں صرف دیکھتا ہے: جو جانچا اس کی فہرست دیتا ہے، وجہ ملے تو بتاتا ہے، اور موزوں مرمت پیش کرتا ہے۔",
    "حصے کا صفحہ اپنی جانچوں کے نیچے اپنی مرمتیں دکھاتا ہے۔ یہ ان چیزوں کے لیے ہیں جن کی اپنی کوئی جانچ نہیں، جیسے پوری پرنٹ قطار خالی کرنا یا کسی ڈرائیو کو اس کا حرف دینا۔ مرمت پہلے دیکھتی ہے، بتاتی ہے کہ وہ کیا بدلے گی، اور <strong>ابھی درست کریں</strong> دبانے کے بعد ہی اسے بدلتی ہے۔",
    "جو مرمت بیچ میں رک گئی یا ری اسٹارٹ کی منتظر ہے، وہ تاریخ میں سب سے اوپر <strong>نامکمل مرمتیں</strong> کے تحت ہوتی ہے۔ <strong>دوبارہ جانچیں</strong> کچھ مرمت کیے بغیر اسے دیکھتا ہے۔ <strong>ریکارڈ بند کریں</strong> اسی مرمت کو دوبارہ چلنے دیتا ہے۔"
  ],
  "vi": [
    "Tìm kiếm cũng tìm được các sự cố thường ngày, như máy in ngoại tuyến hay Wi-Fi liên tục bị ngắt. Nhập điều đang gặp trục trặc và mở kết quả trong thẻ riêng. Ở đó KillerBench chỉ xem: liệt kê những gì đã kiểm tra, nêu nguyên nhân khi tìm thấy và đề xuất cách sửa phù hợp.",
    "Trang của một lĩnh vực liệt kê các sửa chữa bên dưới các kiểm tra. Chúng dành cho những việc không có kiểm tra riêng, như xóa toàn bộ hàng đợi in hay gán ký tự cho một ổ đĩa. Một sửa chữa sẽ xem trước, cho biết sẽ thay đổi gì và chỉ thay đổi sau khi bạn nhấn <strong>Sửa bây giờ</strong>.",
    "Sửa chữa bị gián đoạn hoặc đang chờ khởi động lại nằm ở đầu Lịch sử, dưới mục <strong>Sửa chữa chưa hoàn tất</strong>. <strong>Kiểm tra lại</strong> xem nó mà không sửa gì. <strong>Đóng bản ghi</strong> cho phép chạy lại cùng một sửa chữa."
  ],
  "zh-cn": [
    "搜索也能找到日常问题，例如打印机脱机或 Wi-Fi 经常断开。输入出了什么问题，然后在单独的标签页中打开结果。KillerBench 在那里只查看：列出检查过的内容，找到原因时会指出，并提供合适的修复。",
    "领域页面在检查下方列出其修复。它们用于没有单独检查的事项，例如清空整个打印队列或为驱动器分配盘符。修复会先查看，说明将更改什么，只有在你按下<strong>立即修复</strong>后才会更改。",
    "中断的修复或等待重启的修复，会显示在历史记录顶部的<strong>未完成的修复</strong>下。<strong>重新检查</strong>只查看，不修复任何内容。<strong>关闭记录</strong>后，同一修复可以再次运行。"
  ],
  "zh": [
    "搜尋也能找到日常問題，例如印表機離線或 Wi-Fi 經常斷線。輸入出了什麼問題，然後在單獨的分頁中開啟結果。KillerBench 在那裡只查看：列出檢查過的內容，找到原因時會指出，並提供合適的修復。",
    "領域頁面在檢查下方列出其修復。它們用於沒有單獨檢查的事項，例如清空整個列印佇列或為磁碟機指派代號。修復會先查看，說明將變更什麼，只有在你按下<strong>立即修正</strong>後才會變更。",
    "中斷的修復或等待重新啟動的修復，會顯示在歷程記錄頂端的<strong>未完成的修復</strong>下。<strong>重新檢查</strong>只查看，不修復任何內容。<strong>關閉記錄</strong>後，同一項修復可以再次執行。"
  ]
  });

  add(["win_finish", "win_topic"], {
  "ar": ["عند انتهائه، يحل <strong>التقرير المقروء</strong> محلها.", "يشرح <a href=\"#workspace\">مساحة العمل</a> الأقسام والمخرجات والاختصارات."],
  "bn": ["শেষ হলে তার জায়গায় <strong>পাঠযোগ্য রিপোর্ট</strong> আসে।", "<a href=\"#workspace\">ওয়ার্কস্পেস</a> বিভাগ, আউটপুট ও শর্টকাট ব্যাখ্যা করে।"],
  "cs": ["Po dokončení jej nahradí <strong>Čitelná zpráva</strong>.", "<a href=\"#workspace\">Pracovní prostor</a> vysvětluje sekce, výstup a klávesové zkratky."],
  "de": ["Danach tritt der <strong>Lesbare Bericht</strong> an ihre Stelle.", "<a href=\"#workspace\">Der Arbeitsbereich</a> erklärt Bereiche, Ausgabe und Tastenkürzel."],
  "es": ["Al terminar, la sustituye el <strong>Informe legible</strong>.", "<a href=\"#workspace\">El espacio de trabajo</a> explica las secciones, la salida y los atajos."],
  "fa": ["وقتی تمام شد، <strong>گزارش خوانا</strong> جای آن را می‌گیرد.", "<a href=\"#workspace\">میز کار</a> بخش‌ها، خروجی و میان‌برها را توضیح می‌دهد."],
  "fr": ["À la fin, le <strong>Rapport lisible</strong> prend sa place.", "<a href=\"#workspace\">L'espace de travail</a> explique les sections, la sortie et les raccourcis."],
  "he": ["בסיום, <strong>דוח קריא</strong> תופס את מקומו.", "<a href=\"#workspace\">סביבת העבודה</a> מסבירה את הקטעים, הפלט והקיצורים."],
  "hi": ["पूरा होने पर उसकी जगह <strong>पठनीय रिपोर्ट</strong> आ जाती है।", "<a href=\"#workspace\">वर्कस्पेस</a> अनुभागों, आउटपुट और शॉर्टकट को समझाता है।"],
  "hu": ["Amikor befejeződik, az <strong>Olvasható jelentés</strong> lép a helyére.", "<a href=\"#workspace\">A munkaterület</a> bemutatja a szakaszokat, a kimenetet és a billentyűparancsokat."],
  "id": ["Setelah selesai, <strong>Laporan yang mudah dibaca</strong> menggantikannya.", "<a href=\"#workspace\">Ruang kerja</a> menjelaskan bagian, keluaran, dan pintasan."],
  "it": ["Al termine, il <strong>Rapporto leggibile</strong> prende il suo posto.", "<a href=\"#workspace\">L'area di lavoro</a> spiega sezioni, output e scorciatoie."],
  "ja": ["完了すると、代わりに <strong>読みやすいレポート</strong> が表示されます。", "<a href=\"#workspace\">ワークスペース</a> では、セクション、出力、ショートカットについて説明します。"],
  "kk": ["Аяқталғанда оның орнына <strong>Оқылатын есеп</strong> шығады.", "<a href=\"#workspace\">Жұмыс аймағы</a> бөлімдерді, шығысты және пернелер тіркесімдерін түсіндіреді."],
  "ko": ["완료되면 그 자리에 <strong>읽기 쉬운 보고서</strong>가 표시됩니다.", "<a href=\"#workspace\">작업 영역</a>에서 섹션, 출력, 바로 가기 키를 설명합니다."],
  "nb": ["Når den er ferdig, tar <strong>Lesbar rapport</strong> over plassen.", "<a href=\"#workspace\">Arbeidsområdet</a> forklarer seksjonene, utdataene og hurtigtastene."],
  "pl": ["Po zakończeniu w tym miejscu pojawia się <strong>Czytelny raport</strong>.", "<a href=\"#workspace\">Obszar roboczy</a> wyjaśnia sekcje, wyniki i skróty."],
  "pt": ["Ao terminar, o <strong>Relatório legível</strong> toma o lugar dela.", "<a href=\"#workspace\">A área de trabalho</a> explica as seções, a saída e os atalhos."],
  "ru": ["По завершении на том же месте открывается <strong>Читаемый отчёт</strong>.", "<a href=\"#workspace\">Рабочая область</a> описывает разделы, вывод и сочетания клавиш."],
  "sl": ["Po koncu ga zamenja <strong>Pregledno poročilo</strong>.", "<a href=\"#workspace\">Delovno okolje</a> pojasnjuje razdelke, izpis in bližnjice."],
  "sv": ["När den är klar tar <strong>Läsbar rapport</strong> dess plats.", "<a href=\"#workspace\">Arbetsytan</a> beskriver avsnitten, utdata och kortkommandona."],
  "tr": ["Tarama bittiğinde yerini <strong>Okunabilir rapor</strong> alır.", "<a href=\"#workspace\">Çalışma alanı</a> bölümleri, çıktıyı ve kısayolları açıklar."],
  "uk": ["Після завершення на тому самому місці відкривається <strong>Зрозумілий звіт</strong>.", "<a href=\"#workspace\">Робоча область</a> пояснює розділи, вивід та сполучення клавіш."],
  "ur": ["ختم ہونے پر اس کی جگہ <strong>قابل مطالعہ رپورٹ</strong> لے لیتی ہے۔", "<a href=\"#workspace\">ورک اسپیس</a> سیکشنز، آؤٹ پٹ اور شارٹ کٹس کی وضاحت کرتی ہے۔"],
  "vi": ["Khi hoàn tất, <strong>Báo cáo dễ đọc</strong> sẽ thay vào chỗ đó.", "<a href=\"#workspace\">Không gian làm việc</a> giải thích các mục, đầu ra và phím tắt."],
  "zh-cn": ["完成后，原处会显示 <strong>可读报告</strong>。", "<a href=\"#workspace\">工作区</a> 介绍分区、输出和快捷键。"],
  "zh": ["完成後，原處會顯示 <strong>可讀報告</strong>。", "<a href=\"#workspace\">工作區</a> 介紹區段、輸出和快速鍵。"]
  });

  add(["win_languages", "win_english"], {
  "ar": ["يأتي KillerBench بـ 30 لغة، ويُطبَّق اختيار لغة جديدة فورًا.", "تتبع الأسماء والشروح والتقرير المحفوظ اللغة التي تختارها. أما ما تجده الفحوصات فمكتوب بالإنجليزية، وكذلك المخرجات الخام وسطر الأوامر."],
  "bn": ["KillerBench ৩০টি ভাষায় আছে, আর নতুন ভাষা বাছলে তা সঙ্গে সঙ্গে চালু হয়।", "নাম, ব্যাখ্যা ও সংরক্ষিত রিপোর্ট আপনার বেছে নেওয়া ভাষায় থাকে। পরীক্ষায় যা পাওয়া যায় তা ইংরেজিতে লেখা, কাঁচা আউটপুট ও কমান্ড লাইনও তাই।"],
  "cs": ["KillerBench má 30 jazyků a nová volba platí okamžitě.", "Názvy, vysvětlení i uložený přehled jsou ve zvoleném jazyce. Co kontroly zjistí, je napsané anglicky, stejně jako surový výstup a příkazový řádek."],
  "de": ["KillerBench hat 30 Sprachen, und ein Wechsel gilt sofort.", "Namen, Erklärungen und ein gespeicherter Bericht folgen der gewählten Sprache. Was eine Prüfung findet, ist auf Englisch, ebenso die Rohausgabe und die Befehlszeile."],
  "es": ["KillerBench tiene 30 idiomas y el cambio se aplica al instante.", "Los nombres, las explicaciones y el informe guardado siguen el idioma que elijas. Lo que encuentra una comprobación está escrito en inglés, igual que la salida sin procesar y la línea de comandos."],
  "fa": ["KillerBench به 30 زبان است و زبان تازه بلافاصله اعمال می‌شود.", "نام‌ها، توضیح‌ها و گزارش ذخیره‌شده به زبانی هستند که انتخاب می‌کنید. آنچه هر بررسی پیدا می‌کند به انگلیسی نوشته شده است، خروجی خام و خط فرمان هم همین‌طور."],
  "fr": ["KillerBench est disponible en 30 langues, et un changement s’applique aussitôt.", "Les noms, les explications et un rapport enregistré suivent la langue choisie. Les résultats des vérifications sont rédigés en anglais, tout comme la sortie brute et la ligne de commande."],
  "he": ["ל-KillerBench יש 30 שפות, ובחירה חדשה חלה מיד.", "השמות, ההסברים והדוח השמור הם בשפה שנבחרה. מה שבדיקה מוצאת כתוב באנגלית, וכך גם הפלט הגולמי ושורת הפקודה."],
  "hi": ["KillerBench 30 भाषाओं में है, और नई भाषा चुनते ही लागू हो जाती है।", "नाम, व्याख्याएँ और सहेजी गई रिपोर्ट आपकी चुनी हुई भाषा में होती हैं। जाँच को जो मिलता है, वह अंग्रेज़ी में लिखा होता है, और कच्चा आउटपुट तथा कमांड लाइन भी अंग्रेज़ी में हैं।"],
  "hu": ["A KillerBench 30 nyelven érhető el, és a váltás azonnal érvényes.", "A nevek, a magyarázatok és a mentett jelentés a választott nyelven jelennek meg. Az ellenőrzések eredménye angol, ahogy a nyers kimenet és a parancssor is."],
  "id": ["KillerBench tersedia dalam 30 bahasa, dan pilihan baru langsung berlaku.", "Nama, penjelasan, dan laporan yang disimpan mengikuti bahasa yang Anda pilih. Temuan pemeriksaan ditulis dalam bahasa Inggris, begitu juga keluaran mentah dan baris perintah."],
  "it": ["KillerBench è disponibile in 30 lingue e il cambio ha effetto subito.", "I nomi, le spiegazioni e un rapporto salvato seguono la lingua scelta. Ciò che un controllo trova è scritto in inglese, come pure l'output grezzo e la riga di comando."],
  "ja": ["KillerBenchは30言語に対応していて、選んだ言語はすぐに反映されます。", "名前、説明、保存したレポートは、選んだ言語で表示されます。チェックで見つかった内容、生の出力、コマンドラインは英語です。"],
  "kk": ["KillerBench 30 тілде жұмыс істейді, жаңа тіл бірден қолданылады.", "Атаулар, түсіндірмелер және сақталған есеп сіз таңдаған тілде болады. Тексеру тапқан нәрсе ағылшын тілінде жазылған, шикі шығыс пен пәрмен жолы да солай."],
  "ko": ["KillerBench는 30개 언어를 지원하며, 새로 고른 언어는 바로 적용됩니다.", "이름, 설명, 저장한 보고서는 선택한 언어로 표시됩니다. 검사에서 발견한 내용은 영어로 되어 있고, 원시 출력과 명령줄도 영어입니다."],
  "nb": ["KillerBench har 30 språk, og et nytt valg gjelder med en gang.", "Navn, forklaringer og en lagret rapport følger språket du velger. Det en kontroll finner, står på engelsk, og det gjør også rå utdata og kommandolinjen."],
  "pl": ["KillerBench ma 30 języków, a nowy wybór działa od razu.", "Nazwy, wyjaśnienia i zapisany raport są w wybranym języku. To, co znajdzie kontrola, jest napisane po angielsku, podobnie jak surowe wyjście i wiersz polecenia."],
  "pt": ["O KillerBench tem 30 idiomas, e a nova escolha vale na hora.", "Os nomes, as explicações e um relatório salvo seguem o idioma escolhido. O que uma verificação encontra está escrito em inglês, assim como a saída bruta e a linha de comando."],
  "ru": ["В KillerBench 30 языков, и новый выбор действует сразу.", "Названия, пояснения и сохранённый отчёт выводятся на выбранном языке. То, что находит проверка, написано на английском, как и необработанный вывод и командная строка."],
  "sl": ["KillerBench ima 30 jezikov, nova izbira pa velja takoj.", "Imena, razlage in shranjeno poročilo so v izbranem jeziku. Kar preverjanje ugotovi, je zapisano v angleščini, prav tako neobdelani izpis in ukazna vrstica."],
  "sv": ["KillerBench finns på 30 språk, och ett nytt val gäller direkt.", "Namn, förklaringar och en sparad rapport följer det språk du väljer. Det en kontroll hittar är skrivet på engelska, och det är också rå utdata och kommandoraden."],
  "tr": ["KillerBench 30 dilde kullanılabilir ve yeni seçim hemen geçerli olur.", "Adlar, açıklamalar ve kaydedilen rapor seçtiğiniz dilde olur. Bir denetimin bulduğu şeyler İngilizce yazılır; ham çıktı ve komut satırı da İngilizcedir."],
  "uk": ["KillerBench має 30 мов, і новий вибір діє одразу.", "Назви, пояснення та збережений звіт подаються вибраною мовою. Те, що знаходить перевірка, написано англійською, як і вихідні дані та командний рядок."],
  "ur": ["KillerBench میں 30 زبانیں ہیں، اور نئی زبان فوراً لاگو ہو جاتی ہے۔", "نام، وضاحتیں اور محفوظ کی گئی رپورٹ آپ کی منتخب کردہ زبان میں ہوتی ہیں۔ جانچ کو جو ملتا ہے وہ انگریزی میں لکھا ہوتا ہے، اور خام آؤٹ پٹ اور کمانڈ لائن بھی انگریزی میں ہیں۔"],
  "vi": ["KillerBench có 30 ngôn ngữ, và ngôn ngữ mới được áp dụng ngay.", "Tên gọi, phần giải thích và báo cáo đã lưu theo ngôn ngữ bạn chọn. Những gì một mục kiểm tra tìm thấy được viết bằng tiếng Anh, đầu ra thô và dòng lệnh cũng vậy."],
  "zh-cn": ["KillerBench 有 30 种语言，选择新语言后立即生效。", "名称、说明和保存的报告都使用您选择的语言。检查的发现以英文显示，原始输出和命令行也是英文。"],
  "zh": ["KillerBench 有 30 種語言，選擇新語言後立即生效。", "名稱、說明和儲存的報告都使用您選擇的語言。檢查找到的內容是以英文寫成的，原始輸出和命令列也是英文。"]
  });

  add(["win_undo"], {
  "ar": ["اختر الإعداد مرة أخرى. يعرض KillerBench آخر تغيير أجراه عليه، ويعيد <strong>التراجع عن هذا التغيير</strong> القيمة السابقة. وإذا تغيّر الإعداد مرة أخرى منذ ذلك الحين، يخبرك KillerBench بذلك بدلًا من ذلك."],
  "bn": ["সেটিংটি আবার বেছে নিন। KillerBench এতে করা তার শেষ পরিবর্তনটি দেখায়, আর <strong>এই পরিবর্তনটি পূর্বাবস্থায় ফেরান</strong> আগের মানটি ফিরিয়ে আনে। এরপর সেটিংটি আবার পরিবর্তন করা হয়ে থাকলে KillerBench তার বদলে সেটাই জানায়।"],
  "cs": ["Zvolte nastavení znovu. KillerBench ukáže svou poslední změnu a <strong>Vrátit tuto změnu</strong> obnoví předchozí hodnotu. Pokud se nastavení od té doby znovu změnilo, KillerBench to místo toho oznámí."],
  "de": ["Wählen Sie die Einstellung noch einmal. KillerBench zeigt seine letzte Änderung daran, und <strong>Diese Änderung rückgängig machen</strong> stellt den alten Wert wieder her. Wurde die Einstellung seitdem wieder geändert, sagt KillerBench das stattdessen."],
  "es": ["Vuelve a elegir la configuración. KillerBench muestra el último cambio que le hizo, y <strong>Deshacer este cambio</strong> recupera el valor anterior. Si la configuración se ha vuelto a cambiar desde entonces, KillerBench te lo dice en su lugar."],
  "fa": ["تنظیم را دوباره انتخاب کنید. KillerBench آخرین تغییری را که در آن داده نشان می‌دهد و <strong>واگرد این تغییر</strong> مقدار قبلی را برمی‌گرداند. اگر تنظیم از آن زمان دوباره تغییر کرده باشد، KillerBench به‌جای آن همین را می‌گوید."],
  "fr": ["Choisissez de nouveau le paramètre. KillerBench affiche la dernière modification qu’il y a faite, et <strong>Rétablir l'ancienne valeur</strong> la défait. Si le paramètre a encore été modifié depuis, KillerBench vous le dit à la place."],
  "he": ["בוחרים שוב את ההגדרה. KillerBench מציג את השינוי האחרון שעשה בה, ו<strong>החזרת הערך הקודם</strong> מבטל אותו. אם ההגדרה השתנתה שוב מאז, KillerBench אומר זאת במקום."],
  "hi": ["सेटिंग फिर से चुनें। KillerBench उसमें किया अपना पिछला बदलाव दिखाता है, और <strong>यह बदलाव पूर्ववत करें</strong> पुराना मान वापस लाता है। अगर उसके बाद सेटिंग फिर बदली गई है, तो KillerBench इसके बजाय यही बताता है।"],
  "hu": ["Válassza ki újra a beállítást. A KillerBench megmutatja, mit módosított rajta utoljára, és a <strong>Módosítás visszavonása</strong> visszaállítja a korábbi értéket. Ha a beállítás azóta újra megváltozott, a KillerBench ehelyett ezt közli."],
  "id": ["Pilih lagi pengaturannya. KillerBench menampilkan perubahan terakhir yang dibuatnya, dan <strong>Urungkan perubahan ini</strong> mengembalikan nilai lama. Jika pengaturan sudah diubah lagi sejak itu, KillerBench memberitahukannya sebagai gantinya."],
  "it": ["Scegli di nuovo l'impostazione. KillerBench mostra l'ultima modifica che vi ha fatto, e <strong>Ripristina il valore precedente</strong> la annulla. Se da allora l'impostazione è stata cambiata di nuovo, KillerBench te lo dice."],
  "ja": ["設定をもう一度選択します。KillerBenchが最後に行った変更が表示され、<strong>この変更を元に戻す</strong> で以前の値に戻せます。その後に設定がもう一度変更されていた場合は、代わりにそのことが表示されます。"],
  "kk": ["Параметрді қайта таңдаңыз. KillerBench оған енгізген соңғы өзгерісін көрсетеді, ал <strong>Бұрынғы мәнді қайтару</strong> сол өзгерісті болдырмайды. Содан бері параметр қайта өзгертілсе, KillerBench оның орнына осыны айтады."],
  "ko": ["설정을 다시 선택하세요. KillerBench가 마지막으로 변경한 내용이 표시되고, <strong>이 변경 되돌리기</strong>를 누르면 이전 값으로 돌아갑니다. 그 후에 설정이 다시 변경되었다면 대신 그 사실을 알려 줍니다."],
  "nb": ["Velg innstillingen på nytt. KillerBench viser den siste endringen den gjorde, og <strong>Angre denne endringen</strong> setter den gamle verdien tilbake. Hvis innstillingen er endret igjen siden, sier KillerBench det i stedet."],
  "pl": ["Wybierz ustawienie ponownie. KillerBench pokazuje swoją ostatnią zmianę, a <strong>Cofnij tę zmianę</strong> przywraca poprzednią wartość. Jeśli od tego czasu ustawienie znowu zmieniono, KillerBench zamiast tego o tym informuje."],
  "pt": ["Escolha a configuração de novo. O KillerBench mostra a última alteração que fez nela, e <strong>Desfazer esta alteração</strong> traz de volta o valor anterior. Se a configuração foi alterada de novo desde então, o KillerBench avisa isso."],
  "ru": ["Выберите параметр ещё раз. KillerBench показывает своё последнее изменение, а кнопка <strong>Вернуть прежнее значение</strong> отменяет его. Если с тех пор параметр снова изменили, KillerBench сообщит об этом."],
  "sl": ["Znova izberite nastavitev. KillerBench pokaže svojo zadnjo spremembo, <strong>Razveljavi to spremembo</strong> pa povrne prejšnjo vrednost. Če je bila nastavitev od takrat znova spremenjena, KillerBench namesto tega pove to."],
  "sv": ["Välj inställningen igen. KillerBench visar sin senaste ändring av den, och <strong>Ångra den här ändringen</strong> återställer det gamla värdet. Om inställningen har ändrats igen sedan dess säger KillerBench det i stället."],
  "tr": ["Ayarı yeniden seçin. KillerBench bu ayarda yaptığı son değişikliği gösterir ve <strong>Bu değişikliği geri al</strong> eski değeri geri getirir. Ayar o zamandan beri yeniden değiştirildiyse KillerBench bunun yerine bunu söyler."],
  "uk": ["Виберіть параметр ще раз. KillerBench показує свою останню зміну, а кнопка <strong>Повернути попереднє значення</strong> скасовує її. Якщо відтоді параметр знову змінили, KillerBench повідомить про це."],
  "ur": ["ترتیب دوبارہ منتخب کریں۔ KillerBench اس میں کی گئی اپنی آخری تبدیلی دکھاتا ہے، اور <strong>یہ تبدیلی واپس لیں</strong> پرانی قدر بحال کرتا ہے۔ اگر اس کے بعد ترتیب دوبارہ بدلی گئی ہو تو KillerBench اس کے بجائے یہی بتاتا ہے۔"],
  "vi": ["Chọn lại cài đặt đó. KillerBench cho thấy thay đổi gần nhất mà nó đã thực hiện, và <strong>Hoàn tác thay đổi này</strong> khôi phục giá trị cũ. Nếu cài đặt đã được thay đổi lần nữa kể từ đó, KillerBench sẽ báo cho bạn biết."],
  "zh-cn": ["再次选择该设置。KillerBench 会显示它上一次所做的更改，<strong>撤销此更改</strong> 会恢复旧值。如果此后该设置又被更改过，KillerBench 会改为告诉您这一点。"],
  "zh": ["再次選擇該設定。KillerBench 會顯示它上一次所做的變更，<strong>復原此變更</strong> 會還原舊值。如果此後該設定又被變更過，KillerBench 會改為告訴您這一點。"]
  });

  // Who made a device, and the sizes of the buttons at the foot of the sidebar. Dutch and Thai have them in their own files.
  add(["win_makers", "win_rail"], {
  "ar": ["في صفحات الأجهزة، اكتب معرّف جهاز أو عنوان MAC في مربع الرموز، فيخبرك KillerBench بمن صنع الجهاز. تأتي القوائم مع KillerBench، فلا يُبحث عن شيء عبر الإنترنت.", "انقر على هذه الأزرار بزر الماوس الأيمن لجعلها صغيرة أو متوسطة أو كبيرة."],
  "bn": ["ডিভাইস বিভাগের পাতায় কোডের বাক্সে একটি হার্ডওয়্যার ID বা MAC ঠিকানা লিখুন, KillerBench জানাবে ডিভাইসটি কে তৈরি করেছে। তালিকাগুলো KillerBench-এর সঙ্গেই আসে, তাই অনলাইনে কিছু খোঁজা হয় না।", "বোতামগুলোতে ডান ক্লিক করে সেগুলো ছোট, মাঝারি বা বড় করুন।"],
  "cs": ["Na stránkách oblasti Zařízení zadejte do pole pro kódy ID hardwaru nebo adresu MAC a KillerBench řekne, kdo zařízení vyrobil. Seznamy jsou součástí KillerBench, takže se nic nehledá online.", "Kliknutím pravým tlačítkem na tato tlačítka je nastavíte na malá, střední nebo velká."],
  "de": ["Geben Sie auf den Seiten unter Geräte eine Hardware-ID oder MAC-Adresse in das Codefeld ein, und KillerBench nennt den Hersteller. Die Listen bringt KillerBench mit, online wird nichts nachgeschlagen.", "Mit einem Rechtsklick auf diese Schaltflächen machen Sie sie klein, mittel oder groß."],
  "es": ["En las páginas de Dispositivos, escriba un id. de hardware o una dirección MAC en el cuadro de códigos y KillerBench le dirá quién fabricó el dispositivo. Las listas vienen con KillerBench, así que no se busca nada en línea.", "Haga clic con el botón derecho en estos botones para hacerlos pequeños, medianos o grandes."],
  "fa": ["در صفحه‌های بخش دستگاه‌ها، شناسهٔ سخت‌افزار یا نشانی MAC را در کادر کد بنویسید تا KillerBench بگوید سازندهٔ دستگاه کیست. فهرست‌ها همراه KillerBench هستند، پس چیزی در اینترنت جست‌وجو نمی‌شود.", "روی این دکمه‌ها راست‌کلیک کنید تا کوچک، متوسط یا بزرگ شوند."],
  "fr": ["Dans les pages de Périphériques, saisissez un ID matériel ou une adresse MAC dans la zone de code, et KillerBench indique qui a fabriqué l'appareil. Les listes sont fournies avec KillerBench, donc rien n'est recherché en ligne.", "Un clic droit sur ces boutons permet de les rendre petits, moyens ou grands."],
  "he": ["בדפים שתחת התקנים, הקלידו מזהה חומרה או כתובת MAC בתיבת הקוד, ו-KillerBench יאמר מי ייצר את ההתקן. הרשימות מגיעות עם KillerBench, כך ששום דבר לא מחופש באינטרנט.", "לחצו לחיצה ימנית על הכפתורים האלה כדי להפוך אותם לקטנים, בינוניים או גדולים."],
  "hi": ["डिवाइस के पेजों पर कोड बॉक्स में हार्डवेयर ID या MAC पता लिखें, और KillerBench बताएगा कि डिवाइस किसने बनाया। सूचियाँ KillerBench के साथ आती हैं, इसलिए ऑनलाइन कुछ नहीं खोजा जाता।", "इन बटनों पर राइट-क्लिक करके इन्हें छोटा, मध्यम या बड़ा करें।"],
  "hu": ["A Hardver terület oldalain írjon be egy hardverazonosítót vagy MAC-címet a kódmezőbe, és a KillerBench megmondja, ki gyártotta az eszközt. A listák a KillerBench részei, ezért semmit sem keres az interneten.", "Kattintson a jobb gombbal ezekre a gombokra, és legyenek kicsik, közepesek vagy nagyok."],
  "id": ["Di halaman Perangkat, ketik ID perangkat keras atau alamat MAC di kotak kode, dan KillerBench menyebutkan siapa pembuat perangkat itu. Daftarnya disertakan bersama KillerBench, jadi tidak ada yang dicari secara online.", "Klik kanan tombol-tombol ini untuk membuatnya kecil, sedang, atau besar."],
  "it": ["Nelle pagine di Dispositivi, scrivi un ID hardware o un indirizzo MAC nella casella del codice e KillerBench dice chi ha prodotto il dispositivo. Gli elenchi sono inclusi in KillerBench, quindi non viene cercato nulla online.", "Fai clic con il pulsante destro su questi pulsanti per renderli piccoli, medi o grandi."],
  "ja": ["「デバイス」のページにあるコード欄にハードウェア ID または MAC アドレスを入力すると、KillerBench がそのデバイスのメーカーを表示します。一覧は KillerBench に付属しているため、オンラインで検索することはありません。", "これらのボタンを右クリックすると、小、中、大の大きさを選べます。"],
  "kk": ["Құрылғылар беттеріндегі код өрісіне жабдық идентификаторын немесе MAC мекенжайын жазыңыз, сонда KillerBench құрылғыны кім жасағанын айтады. Тізімдер KillerBench құрамында бар, сондықтан интернеттен ештеңе ізделмейді.", "Бұл батырмаларды кіші, орташа немесе үлкен ету үшін оларды тінтуірдің оң жақ түймесімен басыңыз."],
  "ko": ["장치 페이지의 코드 상자에 하드웨어 ID나 MAC 주소를 입력하면 KillerBench가 장치의 제조사를 알려 줍니다. 목록은 KillerBench에 포함되어 있어 온라인으로 조회하지 않습니다.", "이 버튼을 마우스 오른쪽 버튼으로 클릭하면 작게, 보통, 크게 중에서 크기를 고를 수 있습니다."],
  "nb": ["På sidene under Enheter kan du skrive en maskinvare-ID eller MAC-adresse i kodefeltet, og KillerBench forteller hvem som har laget enheten. Listene følger med KillerBench, så ingenting slås opp på nettet.", "Høyreklikk på disse knappene for å gjøre dem små, middels eller store."],
  "pl": ["Na stronach działu Urządzenia wpisz w polu kodu identyfikator sprzętu lub adres MAC, a KillerBench poda producenta urządzenia. Listy są częścią KillerBench, więc nic nie jest wyszukiwane w internecie.", "Kliknij te przyciski prawym przyciskiem myszy, aby były małe, średnie lub duże."],
  "pt": ["Nas páginas de Dispositivos, digite um ID de hardware ou endereço MAC na caixa de código e o KillerBench informa quem fabricou o dispositivo. As listas acompanham o KillerBench, então nada é pesquisado online.", "Clique com o botão direito nesses botões para deixá-los pequenos, médios ou grandes."],
  "ru": ["На страницах раздела «Устройства» введите в поле кода ИД оборудования или MAC-адрес, и KillerBench назовёт производителя устройства. Списки входят в состав KillerBench, поэтому в интернете ничего не ищется.", "Щёлкните эти кнопки правой кнопкой мыши, чтобы сделать их мелкими, средними или крупными."],
  "sl": ["Na straneh področja Naprave v polje za kodo vnesite ID strojne opreme ali naslov MAC in KillerBench pove, kdo je napravo izdelal. Seznami so priloženi programu KillerBench, zato se v spletu ne išče ničesar.", "Z desnim klikom na te gumbe jih nastavite na majhne, srednje ali velike."],
  "sv": ["På sidorna under Enheter skriver du ett maskinvaru-ID eller en MAC-adress i kodrutan, och KillerBench talar om vem som har tillverkat enheten. Listorna följer med KillerBench, så inget slås upp på nätet.", "Högerklicka på knapparna för att göra dem små, medelstora eller stora."],
  "tr": ["Aygıtlar sayfalarındaki kod kutusuna bir donanım kimliği veya MAC adresi yazın, KillerBench aygıtı kimin ürettiğini söylesin. Listeler KillerBench ile birlikte gelir, bu yüzden internette hiçbir şey aranmaz.", "Bu düğmeleri küçük, orta veya büyük yapmak için üzerlerine sağ tıklayın."],
  "uk": ["На сторінках розділу «Пристрої» введіть у поле коду ідентифікатор обладнання або MAC-адресу, і KillerBench назве виробника пристрою. Списки входять до складу KillerBench, тож в інтернеті нічого не шукається.", "Клацніть ці кнопки правою кнопкою миші, щоб зробити їх малими, середніми або великими."],
  "ur": ["ڈیوائسز کے صفحات پر کوڈ کے خانے میں ہارڈویئر ID یا MAC پتا لکھیں، اور KillerBench بتائے گا کہ ڈیوائس کس نے بنائی۔ فہرستیں KillerBench کے ساتھ آتی ہیں، اس لیے آن لائن کچھ تلاش نہیں کیا جاتا۔", "ان بٹنوں کو چھوٹا، درمیانہ یا بڑا کرنے کے لیے ان پر دائیں کلک کریں۔"],
  "vi": ["Trên các trang trong mục Thiết bị, hãy nhập ID phần cứng hoặc địa chỉ MAC vào ô mã, KillerBench sẽ cho biết ai sản xuất thiết bị đó. Các danh sách đi kèm KillerBench nên không có gì được tra cứu trực tuyến.", "Nhấp chuột phải vào các nút này để chọn cỡ nhỏ, vừa hoặc lớn."],
  "zh-cn": ["在“设备”下的页面中，在代码框里输入硬件 ID 或 MAC 地址，KillerBench 就会告诉您设备的制造商。这些列表随 KillerBench 一起提供，因此不会联网查询。", "右键单击这些按钮，可将其设为小、中或大。"],
  "zh": ["在「裝置」下的頁面中，於代碼方塊輸入硬體識別碼或 MAC 位址，KillerBench 就會告訴您裝置的製造商。這些清單隨 KillerBench 一起提供，因此不會上網查詢。", "以滑鼠右鍵按一下這些按鈕，即可設為小、中或大。"]
  });
}());
