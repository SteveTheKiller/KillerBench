// What the guide says about the lists of device makers that come with KillerBench, in every language. The English text is in help.html.
// Load it after the other kb-i18n files: the six commands it names no longer need a pack, and their lines get the brackets for that here.
(function () {
  var commands = { t1041: "mac-vendor", t1046: "pci-vendor", t1062: "usb-vendor", t959: "bluetooth-company", t1061: "uefi-vendor", t1003: "knowledge-info" };
  var commas = { ar: "، ", fa: "، ", ur: "، ", ja: "、", zh: "、", "zh-cn": "、" };
  // Three sentences: these commands need no pack, a pack that is named is the only one read, and driver-reference still needs one.
  var texts = {
    "ar": "بدءًا من الإصدار 2.0.1 يأتي KillerBench بقوائمه الخاصة لمصنّعي الأجهزة، فلا تحتاج هذه الأوامر إلى حزمة: {list}. وإذا حددت حزمة، فلن تُقرأ سواها. أما <code>driver-reference</code> فما زال يحتاج إلى حزمة.",
    "bn": "2.0.1 থেকে KillerBench-এর সঙ্গে ডিভাইস নির্মাতাদের নিজস্ব তালিকা আসে, তাই এই কমান্ডগুলোর জন্য প্যাক লাগে না: {list}। আপনি কোনো প্যাক উল্লেখ করলে শুধু সেটিই পড়া হয়। <code>driver-reference</code>-এর জন্য এখনও একটি প্যাক লাগে।",
    "cs": "Od verze 2.0.1 má KillerBench vlastní seznamy výrobců zařízení, takže tyto příkazy balíček nepotřebují: {list}. Pokud nějaký uvedete, čte se jen ten. <code>driver-reference</code> balíček stále potřebuje.",
    "de": "Ab 2.0.1 bringt KillerBench eigene Listen der Gerätehersteller mit. Diese Befehle brauchen deshalb kein Paket: {list}. Wenn Sie eines angeben, wird nur dieses gelesen. <code>driver-reference</code> braucht weiterhin ein Paket.",
    "es": "Desde la versión 2.0.1, KillerBench trae sus propias listas de fabricantes de dispositivos, así que estos comandos no necesitan un paquete: {list}. Si indica uno, solo se lee ese. <code>driver-reference</code> sigue necesitando un paquete.",
    "fa": "از نسخه 2.0.1 به بعد، KillerBench فهرست‌های خودش از سازندگان دستگاه‌ها را همراه دارد، بنابراین این فرمان‌ها به بسته نیاز ندارند: {list}. اگر بسته‌ای را مشخص کنید، فقط همان خوانده می‌شود. <code>driver-reference</code> همچنان به بسته نیاز دارد.",
    "fr": "À partir de la version 2.0.1, KillerBench contient ses propres listes de fabricants d'appareils. Ces commandes n'ont donc pas besoin de pack : {list}. Si vous en indiquez un, lui seul est lu. <code>driver-reference</code> a toujours besoin d'un pack.",
    "he": "החל מגרסה 2.0.1, KillerBench מגיע עם רשימות משלו של יצרני התקנים, ולכן הפקודות האלה לא צריכות חבילה: {list}. אם תציינו חבילה, רק היא תיקרא. <code>driver-reference</code> עדיין צריכה חבילה.",
    "hi": "2.0.1 से KillerBench में डिवाइस निर्माताओं की अपनी सूचियाँ आती हैं, इसलिए इन कमांड को पैक की ज़रूरत नहीं है: {list}। अगर आप कोई पैक बताते हैं, तो सिर्फ़ वही पढ़ा जाता है। <code>driver-reference</code> को अब भी पैक चाहिए।",
    "hu": "A 2.0.1-es verziótól a KillerBench saját listákat hoz az eszközgyártókról, ezért ezekhez a parancsokhoz nem kell csomag: {list}. Ha megad egyet, csak azt olvassa be. A <code>driver-reference</code> parancshoz továbbra is kell csomag.",
    "id": "Mulai versi 2.0.1, KillerBench membawa daftar pembuat perangkatnya sendiri, jadi perintah ini tidak memerlukan paket: {list}. Jika Anda menyebutkan satu paket, hanya paket itu yang dibaca. <code>driver-reference</code> tetap memerlukan paket.",
    "it": "Dalla versione 2.0.1 KillerBench include i propri elenchi di produttori di dispositivi, quindi questi comandi non richiedono un pacchetto: {list}. Se ne indichi uno, viene letto solo quello. <code>driver-reference</code> richiede ancora un pacchetto.",
    "ja": "2.0.1 以降の KillerBench にはデバイス メーカーの一覧が含まれているため、次のコマンドにパックは必要ありません: {list}。パックを指定した場合は、そのパックだけが読み取られます。<code>driver-reference</code> には引き続きパックが必要です。",
    "kk": "2.0.1 нұсқасынан бастап KillerBench құрылғы өндірушілерінің өз тізімдерімен бірге келеді, сондықтан мына командаларға бума қажет емес: {list}. Буманы көрсетсеңіз, тек сол оқылады. <code>driver-reference</code> командасына бума әлі де қажет.",
    "ko": "2.0.1부터 KillerBench에는 장치 제조업체 목록이 들어 있으므로 다음 명령에는 팩이 필요하지 않습니다: {list}. 팩을 지정하면 그 팩만 읽습니다. <code>driver-reference</code>에는 여전히 팩이 필요합니다.",
    "nb": "Fra og med 2.0.1 har KillerBench med egne lister over enhetsprodusenter, så disse kommandoene trenger ingen pakke: {list}. Hvis du oppgir en, leses bare den. <code>driver-reference</code> trenger fortsatt en pakke.",
    "pl": "Od wersji 2.0.1 KillerBench ma własne listy producentów urządzeń, więc te polecenia nie wymagają pakietu: {list}. Jeśli go podasz, odczytywany jest tylko ten pakiet. <code>driver-reference</code> nadal wymaga pakietu.",
    "pt": "A partir da versão 2.0.1, o KillerBench traz suas próprias listas de fabricantes de dispositivos, então estes comandos não precisam de um pacote: {list}. Se você indicar um, somente ele será lido. <code>driver-reference</code> ainda precisa de um pacote.",
    "ru": "Начиная с версии 2.0.1 в KillerBench есть собственные списки производителей устройств, поэтому этим командам пакет не нужен: {list}. Если вы укажете пакет, будет прочитан только он. Для <code>driver-reference</code> пакет по-прежнему нужен.",
    "sl": "Od različice 2.0.1 ima KillerBench svoje sezname proizvajalcev naprav, zato ti ukazi ne potrebujejo paketa: {list}. Če ga navedete, se prebere samo ta. <code>driver-reference</code> še vedno potrebuje paket.",
    "sv": "Från och med 2.0.1 har KillerBench med egna listor över enhetstillverkare, så de här kommandona behöver inget paket: {list}. Om du anger ett läses bara det. <code>driver-reference</code> behöver fortfarande ett paket.",
    "tr": "2.0.1 sürümünden itibaren KillerBench kendi aygıt üreticisi listeleriyle gelir, bu yüzden şu komutlar paket gerektirmez: {list}. Bir paket belirtirseniz yalnızca o okunur. <code>driver-reference</code> için hâlâ bir paket gerekir.",
    "uk": "Починаючи з версії 2.0.1 KillerBench має власні списки виробників пристроїв, тому цим командам пакет не потрібен: {list}. Якщо ви вкажете пакет, буде прочитано лише його. Для <code>driver-reference</code> пакет, як і раніше, потрібен.",
    "ur": "2.0.1 سے KillerBench ڈیوائس بنانے والوں کی اپنی فہرستیں ساتھ لاتا ہے، اس لیے ان کمانڈز کو پیک کی ضرورت نہیں: {list}۔ اگر آپ کوئی پیک بتائیں تو صرف وہی پڑھا جاتا ہے۔ <code>driver-reference</code> کو اب بھی پیک چاہیے۔",
    "vi": "Từ bản 2.0.1, KillerBench có sẵn danh sách nhà sản xuất thiết bị của riêng mình, nên các lệnh này không cần gói: {list}. Nếu bạn chỉ định một gói, chỉ gói đó được đọc. <code>driver-reference</code> vẫn cần một gói.",
    "zh": "從 2.0.1 開始，KillerBench 內含自己的裝置製造商清單，因此這些命令不需要套件：{list}。如果您指定了套件，就只會讀取該套件。<code>driver-reference</code> 仍然需要套件。",
    "zh-cn": "从 2.0.1 开始，KillerBench 自带设备制造商列表，因此这些命令不需要知识包：{list}。如果您指定了知识包，则只读取该知识包。<code>driver-reference</code> 仍然需要知识包。"
  };

  Object.keys(texts).forEach(function (locale) {
    var own = I18N[locale];
    if (!own) return;
    var names = Object.keys(commands).map(function (key) { return "<code>" + commands[key] + "</code>"; });
    own.cli_lists_note = texts[locale].replace("{list}", names.join(commas[locale] || ", "));
    Object.keys(commands).forEach(function (key) { own[key] = own[key].replace(" PACK_PATH", " [PACK_PATH]"); });
  });
}());
