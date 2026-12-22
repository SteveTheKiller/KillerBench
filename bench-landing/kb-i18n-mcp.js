// The MCP page's focused checks, in every language. The English text is in mcp.html.
// Load after the other kb-i18n files and before kb.js.
(function () {
  var keys = ["kb_tool_focus_t", "kb_tool_focus_b"];
  var texts = {
  "ar": [
      "فحوصات مركّزة",
      "افحص مجالًا واحدًا في كل مرة، مثل الطباعة أو Windows Update أو برامج التثبيت أو التخزين أو جدار الحماية أو إعدادات الشبكة."
  ],
  "he": [
      "בדיקות ממוקדות",
      "בדיקת תחום אחד בכל פעם, למשל הדפסה, Windows Update, מתקינים, אחסון, חומת אש או הגדרות רשת."
  ],
  "fa": [
      "بررسی‌های متمرکز",
      "هر بار یک حوزه را بررسی می‌کند، مثلاً چاپ، Windows Update، نصب‌کننده‌ها، ذخیره‌سازی، فایروال یا تنظیمات شبکه."
  ],
  "ur": [
      "توجہ مرکوز جانچیں",
      "ایک وقت میں ایک شعبے کی جانچ کریں، جیسے پرنٹنگ، Windows Update، انسٹالرز، اسٹوریج، فائر وال یا نیٹ ورک کی ترتیبات۔"
  ],
  "hi": [
      "केंद्रित जाँच",
      "एक बार में एक क्षेत्र जाँचें, जैसे प्रिंटिंग, Windows Update, इंस्टॉलर, स्टोरेज, फ़ायरवॉल या नेटवर्क सेटिंग।"
  ],
  "id": [
      "Pemeriksaan terfokus",
      "Periksa satu area dalam satu waktu, seperti pencetakan, Windows Update, penginstal, penyimpanan, firewall, atau pengaturan jaringan."
  ],
  "bn": [
      "নির্দিষ্ট পরীক্ষা",
      "একবারে একটি ক্ষেত্র পরীক্ষা করে, যেমন প্রিন্টিং, Windows Update, ইনস্টলার, স্টোরেজ, ফায়ারওয়াল বা নেটওয়ার্ক সেটিংস।"
  ],
  "cs": [
      "Cílené kontroly",
      "Kontroluje vždy jednu oblast, například tisk, Windows Update, instalační programy, úložiště, bránu firewall nebo nastavení sítě."
  ],
  "de": [
      "Gezielte Prüfungen",
      "Prüft jeweils einen Bereich, etwa Drucken, Windows Update, Installationsprogramme, Speicher, Firewall oder Netzwerkeinstellungen."
  ],
  "es": [
      "Comprobaciones específicas",
      "Comprueba un área cada vez, como la impresión, Windows Update, los instaladores, el almacenamiento, el firewall o la configuración de red."
  ],
  "fr": [
      "Vérifications ciblées",
      "Vérifie un domaine à la fois, comme l'impression, Windows Update, les programmes d'installation, le stockage, le pare-feu ou les paramètres réseau."
  ],
  "it": [
      "Controlli mirati",
      "Controlla un'area alla volta, come stampa, Windows Update, programmi di installazione, archiviazione, firewall o impostazioni di rete."
  ],
  "ja": [
      "的を絞ったチェック",
      "印刷、Windows Update、インストーラー、ストレージ、ファイアウォール、ネットワーク設定など、1 つの領域ずつ確認します。"
  ],
  "ko": [
      "집중 점검",
      "인쇄, Windows Update, 설치 프로그램, 저장소, 방화벽, 네트워크 설정 같은 영역을 한 번에 하나씩 점검합니다."
  ],
  "kk": [
      "Мақсатты тексерулер",
      "Бір уақытта бір аймақты тексереді, мысалы басып шығару, Windows Update, орнатқыштар, жад, брандмауэр немесе желі параметрлері."
  ],
  "nb": [
      "Målrettede kontroller",
      "Kontrollerer ett område om gangen, for eksempel utskrift, Windows Update, installasjonsprogrammer, lagring, brannmur eller nettverksinnstillinger."
  ],
  "pl": [
      "Ukierunkowane kontrole",
      "Sprawdza po jednym obszarze, na przykład drukowanie, Windows Update, instalatory, pamięć masową, zaporę lub ustawienia sieci."
  ],
  "hu": [
      "Célzott ellenőrzések",
      "Egyszerre egy területet ellenőriz, például a nyomtatást, a Windows Update-et, a telepítőket, a tárolást, a tűzfalat vagy a hálózati beállításokat."
  ],
  "pt": [
      "Verificações focadas",
      "Verifica uma área por vez, como impressão, Windows Update, instaladores, armazenamento, firewall ou configurações de rede."
  ],
  "ru": [
      "Точечные проверки",
      "Проверяет по одной области за раз, например печать, Windows Update, установщики, хранилище, брандмауэр или сетевые параметры."
  ],
  "sl": [
      "Ciljni pregledi",
      "Preveri eno področje naenkrat, na primer tiskanje, Windows Update, namestitvene programe, shrambo, požarni zid ali omrežne nastavitve."
  ],
  "sv": [
      "Riktade kontroller",
      "Kontrollera ett område i taget, till exempel utskrift, Windows Update, installationsprogram, lagring, brandvägg eller nätverksinställningar."
  ],
  "tr": [
      "Odaklı denetimler",
      "Her seferinde tek bir alanı denetler, örneğin yazdırma, Windows Update, yükleyiciler, depolama, güvenlik duvarı veya ağ ayarları."
  ],
  "uk": [
      "Цільові перевірки",
      "Перевіряє по одній ділянці за раз, наприклад друк, Windows Update, інсталятори, сховище, брандмауер або мережеві параметри."
  ],
  "vi": [
      "Kiểm tra có trọng tâm",
      "Kiểm tra từng khu vực một, chẳng hạn như in ấn, Windows Update, trình cài đặt, lưu trữ, tường lửa hoặc cài đặt mạng."
  ],
  "zh-cn": [
      "针对性检查",
      "一次检查一个方面，例如打印、Windows 更新、安装程序、存储、防火墙或网络设置。"
  ],
  "zh": [
      "針對性檢查",
      "一次檢查一個面向，例如列印、Windows Update、安裝程式、儲存體、防火牆或網路設定。"
  ]
  };
  Object.keys(texts).forEach(function (locale) {
    if (!I18N[locale]) return;
    keys.forEach(function (key, i) { I18N[locale][key] = texts[locale][i]; });
  });

  // The one-line KillerBench note on the Install tab, and the prompt on the repairs card.
  var cardKeys = ["kb_card_need", "kb_card_repair_x"];
  var cards = {
  "es": ["KillerMCP no incluye KillerBench. Instálalo primero desde <a href=\"help.html#setup\">Descarga y configuración</a>.", "killerbench muestra las reparaciones que puedes ejecutar"],
  "fr": ["KillerMCP n'inclut pas KillerBench. Installez-le d'abord depuis <a href=\"help.html#setup\">Téléchargement et configuration</a>.", "killerbench liste les réparations que tu peux exécuter"],
  "de": ["KillerMCP enthält KillerBench nicht. Installieren Sie es zuerst über <a href=\"help.html#setup\">Download und Einrichtung</a>.", "killerbench liste die Reparaturen auf, die du ausführen kannst"],
  "it": ["KillerMCP non include KillerBench. Installalo prima da <a href=\"help.html#setup\">Download e configurazione</a>.", "killerbench elenca le riparazioni che puoi eseguire"],
  "pt": ["O KillerMCP não inclui o KillerBench. Instale-o primeiro em <a href=\"help.html#setup\">Download e configuração</a>.", "killerbench liste os reparos que você pode executar"],
  "nb": ["KillerMCP inkluderer ikke KillerBench. Installer det først fra <a href=\"help.html#setup\">Nedlasting og oppsett</a>.", "killerbench vis reparasjonene du kan kjøre"],
  "sv": ["KillerMCP innehåller inte KillerBench. Installera det först via <a href=\"help.html#setup\">Hämta och installera</a>.", "killerbench lista reparationerna du kan köra"],
  "pl": ["KillerMCP nie zawiera KillerBench. Najpierw zainstaluj go ze strony <a href=\"help.html#setup\">Pobieranie i konfiguracja</a>.", "killerbench pokaż naprawy, które możesz uruchomić"],
  "cs": ["KillerMCP neobsahuje KillerBench. Nejprve jej nainstalujte ze stránky <a href=\"help.html#setup\">Stažení a nastavení</a>.", "killerbench vypiš opravy, které můžeš spustit"],
  "sl": ["KillerMCP ne vključuje programa KillerBench. Najprej ga namestite s strani <a href=\"help.html#setup\">Prenos in namestitev</a>.", "killerbench naštej popravila, ki jih lahko zaženeš"],
  "hu": ["A KillerMCP nem tartalmazza a KillerBench alkalmazást. Először telepítse a <a href=\"help.html#setup\">Letöltés és beállítás</a> oldalról.", "killerbench sorold fel a javításokat, amelyeket futtathatsz"],
  "tr": ["KillerMCP, KillerBench'i içermez. Önce <a href=\"help.html#setup\">İndirme ve kurulum</a> sayfasından yükleyin.", "killerbench çalıştırabileceğin onarımları listele"],
  "ru": ["KillerBench не входит в состав KillerMCP. Сначала установите его из раздела <a href=\"help.html#setup\">Загрузка и настройка</a>.", "killerbench покажи исправления, которые ты можешь запустить"],
  "uk": ["KillerBench не входить до складу KillerMCP. Спершу встановіть його з розділу <a href=\"help.html#setup\">Завантаження й налаштування</a>.", "killerbench покажи виправлення, які ти можеш запустити"],
  "kk": ["KillerMCP құрамында KillerBench жоқ. Алдымен оны <a href=\"help.html#setup\">Жүктеу және орнату</a> бетінен орнатыңыз.", "killerbench іске қоса алатын жөндеулерді көрсет"],
  "vi": ["KillerMCP không bao gồm KillerBench. Trước tiên hãy cài đặt từ <a href=\"help.html#setup\">Tải xuống và thiết lập</a>.", "killerbench liệt kê các bản sửa chữa bạn có thể chạy"],
  "id": ["KillerMCP tidak menyertakan KillerBench. Instal terlebih dahulu dari <a href=\"help.html#setup\">Unduh dan penyiapan</a>.", "killerbench tampilkan perbaikan yang bisa kamu jalankan"],
  "ja": ["KillerMCP に KillerBench は含まれていません。先に <a href=\"help.html#setup\">ダウンロードとセットアップ</a> からインストールしてください。", "killerbench 実行できる修復を一覧にして"],
  "ko": ["KillerMCP에는 KillerBench가 포함되어 있지 않습니다. 먼저 <a href=\"help.html#setup\">다운로드 및 설치</a>에서 설치하십시오.", "killerbench 실행할 수 있는 복구를 나열해 줘"],
  "zh-cn": ["KillerMCP 不包含 KillerBench。请先从<a href=\"help.html#setup\">下载和设置</a>安装。", "killerbench 列出你可以运行的修复"],
  "zh": ["KillerMCP 不包含 KillerBench。請先從<a href=\"help.html#setup\">下載與設定</a>安裝。", "killerbench 列出你可以執行的修復"],
  "bn": ["KillerMCP-তে KillerBench অন্তর্ভুক্ত নেই। আগে <a href=\"help.html#setup\">ডাউনলোড ও সেটআপ</a> থেকে এটি ইনস্টল করুন।", "killerbench তুমি যে মেরামতগুলো চালাতে পারো সেগুলোর তালিকা দাও"],
  "hi": ["KillerMCP में KillerBench शामिल नहीं है। पहले इसे <a href=\"help.html#setup\">डाउनलोड और सेटअप</a> से इंस्टॉल करें।", "killerbench जो मरम्मत तुम चला सकते हो उनकी सूची दिखाओ"],
  "ar": ["لا يتضمن KillerMCP برنامج KillerBench. ثبّته أولًا من <a href=\"help.html#setup\">التنزيل والإعداد</a>.", "killerbench اعرض الإصلاحات التي يمكنك تشغيلها"],
  "he": ["KillerMCP אינו כולל את KillerBench. התקינו אותו קודם מתוך <a href=\"help.html#setup\">הורדה והגדרה</a>.", "killerbench הצג את התיקונים שאפשר להפעיל"],
  "fa": ["KillerMCP شامل KillerBench نیست. ابتدا آن را از <a href=\"help.html#setup\">دانلود و راه‌اندازی</a> نصب کنید.", "killerbench تعمیرهایی را که می‌توانی اجرا کنی فهرست کن"],
  "ur": ["KillerMCP میں KillerBench شامل نہیں ہے۔ پہلے اسے <a href=\"help.html#setup\">ڈاؤن لوڈ اور سیٹ اپ</a> سے انسٹال کریں۔", "killerbench ان مرمتوں کی فہرست دکھاؤ جو تم چلا سکتے ہو"]
  };
  Object.keys(cards).forEach(function (locale) {
    if (!I18N[locale]) return;
    cardKeys.forEach(function (key, i) { I18N[locale][key] = cards[locale][i]; });
  });

  // The repair switch is in App Settings, not About.
  I18N.sv.t1363 = "Reparationer är avstängda tills du aktiverar dem i avsnittet KillerMCP under Appinställningar i KillerBench. Varje reparation förhandsgranskas först, Windows ber om administratörsgodkännande, och störande reparationer kräver dessutom ditt godkännande på skrivbordet.";
  I18N.ko.t1363 = "복구는 KillerBench 앱 설정의 KillerMCP 섹션에서 켜기 전까지 꺼져 있습니다. 각 복구는 먼저 미리 보기가 제공되고, Windows가 관리자 승인을 요청하며, 중단을 유발하는 복구는 바탕 화면에서 사용자의 승인도 필요합니다.";
}());
