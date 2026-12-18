# Türkçe kurulum

Bu depo dört aracı içerir: Select Geometric Equals, Stud Holes, Open Seperate Drawing ve Bulk Attribute Editor. HiCAD 2026 gerekir; HELiOS gerekmez.

1. Depoyu yerel bir klasöre indir. ZIP indirdiysen, güvenilir dosyanın **Özellikler → Engellemeyi kaldır** seçeneğini açıp sonra çıkart.
2. HiCAD'i bu Windows kullanıcısıyla en az bir kez açmış ol. Depo klasöründe PowerShell aç.
3. Aşağıdaki yola kendi HiCAD kurulum klasörünü yaz:

   ```powershell
   .\build.ps1 -HiCadRoot 'C:\HiCAD'
   .\install.ps1 -HiCadRoot 'C:\HiCAD' -Preview
   ```

4. Derleme başarılıysa HiCAD'i kapat ve kurulumu çalıştır:

   ```powershell
   .\install.ps1 -HiCadRoot 'C:\HiCAD'
   ```

5. HiCAD'i yeniden aç. **Selection Tools** sekmesini kontrol et. Gizliyse **Einstellungen → Ribbonkategorien…** listesini kontrol et.
6. **Open Seperate Drawing → Change Folder** ile kendi tek parça çizim klasörünü seç.

HiCAD Program Files altında kuruluysa aynı komutlarda tırnak içindeki yolu değiştir; kurulum için yönetici PowerShell gerekebilir. Farklı kullanıcı profili kullanıyorsan `-ProfileRoot` parametresini belirt.

Kurulum mevcut dosyaları değiştirmeden önce `Backups` altında tarihli ve doğrulanmış yedek oluşturur. Önizleme modu kurulum dosyalarına yazmaz. Mevcut Selection Tools sekmesi güncellenir; kişisel eklemelerin varsa önce incele. Diğer sekmeler korunur. Çizimlere veya Teileattribute ayarlarına dokunulmaz.

İlk kullanımda bir çizim kopyasında dene. Stud Holes geometriyi, Bulk Attribute Editor parça özelliklerini değiştirir. Ayrıntılar ve geri yükleme için [English installation guide](INSTALL.md), kullanım için [tool guide](TOOLS.md).
