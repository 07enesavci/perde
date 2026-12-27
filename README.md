# Perde

[![CI](https://github.com/07enesavci/perde/actions/workflows/ci.yml/badge.svg)](https://github.com/07enesavci/perde/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/github/license/07enesavci/perde)](LICENSE)
[![Release](https://img.shields.io/github/v/release/07enesavci/perde?sort=semver)](https://github.com/07enesavci/perde/releases)

Seçtiğin pencere dışında bütün ekranı karartan küçük bir Windows programı. Ders çalışırken, okurken, film izlerken gözün başka yere kaymaz.

<img src="docs/perde.png" width="372" alt="Perde penceresi: karanlık ayarı, perdeyi indir düğmesi ve kısayollar">

## İndirme

[**Perde.exe**](../../releases/latest/download/Perde.exe) dosyasını indir ve çift tıkla. Kurulum yok, tek dosya. Kaldırmak için dosyayı ve `%AppData%\Perde` klasörünü sil.

Exe imzalı değildir. Windows ilk açılışta "Windows kişisel bilgisayarınızı korudu" diyebilir: **Ek bilgi**, sonra **Yine de çalıştır**.

## Kullanım

1. Üzerinde çalışacağın pencereye tıkla.
2. `Ctrl + F10` bas. Perde iner, o pencere aydınlık kalır.
3. Yeniden `Ctrl + F10` basınca perde kalkar.

- Başka pencereye geçince ışık da oraya geçer. `Ctrl + Shift + F10` ışığı bulunduğu pencerede tutar.
- Karanlık bölgeye tıklayabilirsin; perde tıklamaları engellemez.
- Karanlığı %10 ile %95 arasında ayarlarsın. Kısayollar üzerlerine tıklanarak değişir.
- Çarpıya basınca program saatin yanında çalışmaya devam eder. Kapatmak için simgeye sağ tıkla, **Çık**'ı seç.

Yönetici izni ve internet gerekmez. Ayarlar `%AppData%\Perde` klasöründedir.

## Bilinen sınırlar

- Özel tam ekran (exclusive fullscreen) oyunların üstünde perde görünmez.
- Başlat menüsü gibi bazı Windows pencereleri perdenin üstünde kalır.

## Derleme

Windows ve .NET SDK 9 veya üstü gerekir. Program .NET Framework 4.8 kullanır; Windows 10 (1903+) ve 11'de hazır gelir.

```
dotnet build Perde.sln -c Release
dotnet test Perde.sln -c Release
```

Exe `src/Perde/bin/Release/net48` klasörüne yazılır. `Category=Desktop` testleri birkaç saniye pencere açar. Gerçek klavye ve fare isteyenler oturum kilitliyken atlanır.
