Beacon Launcher

Made By D-D. Programı paylaşırken D-D atfını koruyun ve uygulamayı kendi çalışmanız olarak sunmayın.

Beacon Launcher, Project Zomboid dedicated sunucusunu Windows bilgisayarında kurup yönetmeni sağlar. Sunucu dosyaları, dünya kayıtları ve modlar host bilgisayarda kalır. Arkadaşların bağlanacakları zaman host bilgisayarın ve sunucu açık olmalı.

Bu kılavuz Beacon Launcher 1.67 ve Türkçe arayüz için yazıldı. Sağ üstteki Language menüsünden English seçebilirsin.

1. Sunucuyu kur

1. BeaconLauncher-1.67.exe dosyasını aç.
2. Soldaki Sunucu sayfasında Sunucu kayıtları → Yeni kayıt ile dünyana bir ad ver. Daha önce kurduğun bir sunucu varsa Kayıt açılır listesinden profilini seç.
3. Kurulum tercihleri altında sunucu dosyalarının konumunu seç. Varsayılan klasörü kullanabilirsin. Steam’in kararlı sürümünü kullanıyorsan Steam dalı alanını boş bırak. Build 41 için legacy41 yaz. Arkadaşların da sunucuyla uyumlu oyun sürümünü kullanmalı.
4. Kur / Güncelle düğmesine bas. İlk kurulumda SteamCMD ve oyun sunucusu indirilir. Konsol sekmesinde “Sunucu dosyaları hazır” mesajını bekle.
5. Sunucu → Başlat ile ilk açılışı yap. Konsolda yönetici parolası istenirse Gizli giriş’i işaretle, parolanı gönder ve istenince aynı parolayı tekrar gönder. Bu, oyun içindeki admin hesabının parolasıdır.
6. Üstte Çevrimiçi göründüğünde sunucu hazırdır. Ayarları düzenlemek için Sunucu → Kaydet ve durdur’a bas ve durumun Çevrimdışı olmasını bekle.

Java azami bellek (GB) alanı sunucunun Java bellek üst sınırıdır. Örneğin 8, bir sonraki açılışta Java’ya 8 GB üst sınır verir. Windows ve aynı bilgisayarda açık olan oyun için de bellek bırak.

2. Arkadaşlarının bağlanmasını sağla

Soldaki Ağ menüsünden bağlantı türünü seç. Aynı ev ağındaki oyuncular Sunucu → Sunucu bağlantı bilgileri bölümündeki Yerel ağ adresini kullanabilir.

Statik public IP’n varsa

1. Ağ → Statik IP → Statik IP ile başlat düğmesine bas. Launcher, Windows güvenlik duvarına gelen UDP izni eklemeyi ve modemde UPnP eşlemesini ayarlamayı dener. Windows ilk izin için yönetici onayı isteyebilir.
2. Sunucu → Sunucu bağlantı bilgileri → Dış IP’yi öğren ile adresini görüntüle. İnternet satırındaki Adresi kopyala düğmesi IP ve oyun portunu birlikte kopyalar.
3. Arkadaşların Project Zomboid’de Join ekranını açıp IP ve portu ilgili alanlara girsin. Oyuncu erişimi bölümünde giriş şifresi belirlediysen onu da paylaş.

UPnP çalışmazsa modeminde UPnP’yi etkinleştir veya profilin iki UDP portunu host bilgisayarın yerel IP’sine manuel yönlendir. Varsayılan portlar 16261 UDP ve 16262 UDP. Oyuncu oyuna eklerken oyun portunu, varsayılan olarak 16261’i, girer. Bağlantıyı kendi ağının dışındaki bir oyuncuyla dene. Project Zomboid portları (https://pzwiki.net/wiki/Dedicated_server#Forwarding_required_ports)

Statik IP’n yoksa veya port açamıyorsan

Ağ → Statik IP olmadan · Tünel sekmesindeki Playit yöntemini kullanabilirsin. İlk kurulumda Playit tarafında bir kez hesap bağlantısı ve tünel oluşturma adımı var.

1. Playit’i indir ve aç düğmesine bas. Açılan Playit penceresindeki adımlarla hesabını bağla.
2. Playit panelini aç düğmesine bas ve bu bilgisayar için Project Zomboid türünde tünel oluştur. Playit iki ardışık port verir. Paneldeki yerel oyun portunu, Playit’in atadığı ilk dış portla aynı yap. Örneğin ilk port 10233 ise oyun portu 10233, ikinci port 10234 olur. Playit’in Windows kurulum kılavuzu (https://playit.gg/support/project-zomboid-windows/)
3. Playit panelindeki sayısal IPv4:port adresini Knox’a yapıştır ve Tünelle başlat’a bas. Knox adresi profil için hatırlar ve sunucuyu tünelin portlarıyla açar. Sonraki kullanımda aynı düğmeyle başlatabilirsin.
4. Tünel adresini kopyala ile adresi arkadaşlarınla paylaş. Oyuncular Playit kurmadan IP ve portu Join ekranına girebilir. Oyun ekranındaki Use Steam Relay seçeneği kapalı olmalı. Host tarafında Playit açık kalmalı.

Dinamik public IPv4’ün varsa ve modemden port yönlendirebiliyorsan Statik IP adlı sekmedeki doğrudan bağlantı akışı da çalışabilir. Dış IP değiştiğinde güncel adresi arkadaşlarınla paylaş. CGNAT altında evdeki modem eşlemesi tek başına yeterli olmayabilir.

3. Steam Workshop modu ekle

1. Sunucuyu Kaydet ve durdur ile kapat.
2. Modlar sekmesini aç. Seçili profilin kaydedilmiş listesi otomatik yüklenir.
3. Mod ekle düğmesine bas. Açılan pencerede mod adı veya Workshop ID yaz; sonuçlar yazdıkça gelir. İstediğin sonuçta Ekle düğmesine bas.
4. Toplu ekleme için Koleksiyondan ekle kartına Steam Workshop koleksiyon bağlantısını yapıştır ve Koleksiyonu getir düğmesine bas. Gelen öğeleri ve modülleri kontrol ederek ekle.
5. Modları kaydet’e bas. Sunucuyu başlattığında oyun eksik Workshop öğelerini indirir. İlk modlu açılış uzun sürebilir. Konsoldaki Workshop: download satırı o an indirilen öğenin ilerlemesini gösterir. Çevrimiçi durumunu bekle.

Bir Workshop öğesi birden fazla modül içerebilir. Bu yüzden Workshop öğesi ve benzersiz etkin mod kimliği sayaçlarının farklı olması normal. Bir modun kimliği Steam açıklamasında yoksa modun mod.info dosyasındaki id= değerini Etkin mod kimlikleri alanına ekle. Modun Workshop sayfasındaki zorunlu bağımlılıkları da listeye ekle.

- Yükleme sırasını otomatik düzenle yereldeki mod dosyalarından okunabilen sıralama kurallarını uygular. Ardından Modları kaydet’e bas. Henüz indirilmemiş modların kuralları ilk açılıştan sonra okunabilir.
- Modları kontrol et ve güncelle sunucu kapalıyken kayıtlı Workshop öğelerini kontrol eder. Gerekiyorsa indirme için sunucuyu başlatır ve oyun hazır olduğunda kapatır.
- Mod dosyalarını aç, seçili öğeyi doğrudan Dosyalar sekmesinde açar. Workshop güncellemeleri elle düzenlenen mod dosyalarının üzerine yazabilir.

4. Günlük kullanım

- Sunucunun hazır olup olmadığını gör — Üst başlıktaki Başlatılıyor, Çevrimiçi, Kapatılıyor veya Çevrimdışı göstergesi
- Oyuncular için giriş şifresi belirle — Sunucu → Oyuncu erişimi → Şifreyi kaydet. Boş kaydetmek şifreyi kaldırır.
- PvP, oyuncu sınırı ve diğer profil ayarlarını düzenle — Sunucu ayarları → Ayar listesi → Ayarları kaydet. Ayarın üstüne gelerek mevcut açıklamayı oku.
- Zombi, dünya ve mod seçeneklerini düzenle — Sandbox ve mod ayarları → Oyun ayarları veya Mod ayarları → Sandbox ayarlarını kaydet. Mod seçenekleri ilgili mod bunları profil dosyasına yazınca görünür.
- Bir dosyayı düzenle veya klasörünü aç — Dosyalar bölümünde dosyaya çift tıkla. Sunucu kapalıyken Ctrl+S ile kaydet. Konumu açmak için Seçileni Gezginde göster’i kullan.
- Bir oyuncuyu admin yap — Sunucu açıkken Yönetim bölümünden daha önce bağlanan kullanıcıyı seç ve Admin yap’a bas.
- Ayrı bir dünya oluştur veya kayıt değiştir — Sunucu → Sunucu kayıtları. Kaydı sil dünyayı, karakter kayıtlarını ve sunucu veritabanını yedeğe taşır.
- Sunucuyu kapat — Sunucu → Kaydet ve durdur. Launcher’ı kapatmadan önce Çevrimdışı durumunu bekle.

Dosyalar nerede?

- Varsayılan sunucu kurulumu %LOCALAPPDATA%\KnoxLauncher\DedicatedServer
- Profil dosyaları %USERPROFILE%\Zomboid\Server
- Dünya kayıtları %USERPROFILE%\Zomboid\Saves\Multiplayer
- Workshop modları seçtiğin sunucu kurulumunun altında steamapps\workshop\content\108600
- Yerel modlar %USERPROFILE%\Zomboid\mods

Bir şey çalışmazsa

- Başlatılıyor durumunda kaldı. Konsol’da ilk yönetici parolası istemi veya ilerleyen bir Workshop indirmesi olup olmadığına bak.
- Yerel ağdan bağlanılıyor, internetten bağlanılmıyor. Güvenlik duvarı iznini ve iki portun yönlendirmesini kontrol et. CGNAT varsa Tünel yolunu dene.
- Mod sürümü uyuşmuyor. Sunucu kapalıyken Modları kontrol et ve güncelle’yi çalıştır. Oyuncuların Steam Workshop indirmeleri de bitmiş olmalı.
- Bir mod görünmüyor. Workshop öğe numarasıyla mod kimliğini ayrı alanlarda kontrol et. Gerekli bağımlılıkları ve oyunun Build sürümünü de doğrula.

Ekli modlarda ara alanı mevcut listeyi isim veya Workshop ID ile filtreler. Mod ekle ise Workshop üzerinde yeni mod arar. Eksik isim ve görseller internetten tamamlanıp önbelleğe alınır.

5. Otomatik launcher güncellemesi
Launcher açılışta GitHub son sürümünü kontrol eder. Yeni sürüm varsa güncellemek isteyip istemediğini sorar. Hayır seçilirse indirme yapılmaz. Evet seçilirse paket indirilir, SHA-256 doğrulaması yapılır ve launcher güncellenerek yeniden başlatılır. Mevcut sürüm sol altta Made By D-D altında görünür. Eski EXE .previous uzantısıyla saklanır. EXE yolu ve kısayollar korunur; dosya adındaki sürüm numarası değişmeyebilir. Yazma izni olan bir klasörde kullan. İnternet hatasında mevcut sürümü kullanmaya devam edebilirsin.

Yönetim: Oyuncu seçerek sunucudan atabilir veya banlayabilirsin. Alt bölümde banlanan oyuncuyu seçip Banı kaldır düğmesini kullan. Sunucu çevrimiçi olmalı.





6. ZombieBuddy ve Viewpoint Trauma sunucu desteği (1.67)
ZombieBuddy ve kullanacağın modları etkinleştir, Modları kaydet'e bas ve sunucuyu başlat. Knox, test edilmiş ZombieBuddy 2.3.4 çalışma dosyasını otomatik hazırlar. Uygun yerel kopya yoksa resmî GitHub paketini indirir ve SHA-256 değerini doğrular. İlk indirmede internet gerekir.
Sunucu için hazırlanan dosyalar kurulum klasöründeki .knox-zombie-buddy içinde tutulur. Orijinal StartServer64.bat ve Workshop JAR'ları değiştirilmez. Başka bir Java agent içeren özel başlangıç betikleriyle çakışma varsa Knox işlemi durdurur.
Sunucu algılama düzeltmesi sayesinde mod.info içinde media/java/client altında tanımlanmış JAR'lar otomatik atlanır. Test edilen Trauma paketinde Viewpoint.jar ve TraumaVisceral.jar atlanır, TraumaSyncServer.jar yüklenir. Paketteki Sync modunun da etkin olduğundan emin ol.
Yeni veya değişmiş Java modunda Konsol'da mod adı ve dosya özetiyle güven sorusu çıkar. Güvendiğin mod için 'Allow this Java mod to load?' sorusuna y, reddetmek için n yazıp Gönder'e bas. 'Save this decision to disk?' sorusunda y, kararını o sunucu profili için saklar. Grafik JAR'larını tek tek reddetmen gerekmez; normalde bu sorulara gelmeden atlanırlar.
Bu destek dedicated server içindir. Oyuncuların kendi bilgisayarlarında ZombieBuddy ve gerekli istemci modlarını kurması gerekir. Uyumluluk, Project Zomboid 42.22.2 / ZombieBuddy 2.3.4 ve Viewpoint Trauma MP test paketiyle doğrulandı; ileride farklı yükleyici sürümleri ayrıca doğrulanmalıdır.

Yönetim: Oyuncuyu seçip Adminliği kaldır düğmesine basarak normal oyuncu yetkisine döndürebilirsin. Sunucu açık ve hazır olmalı. Ayarlar seçili profilden otomatik okunur; Diskten yükle düğmeleri kaldırıldı.

