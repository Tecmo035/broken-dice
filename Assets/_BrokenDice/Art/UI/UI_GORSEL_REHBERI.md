# Broken Dice — UI görseli ekleme rehberi

Oyundaki bütün UI görselleri ve yazı stilleri tek bir dosyadan yönetilir:
`Assets/_BrokenDice/Resources/UI/UITheme.asset`

Prefablar görselin kendisini değil sadece bir **anahtar** bilir (örn. `DiceInHand`).
Görseli değiştirmek için prefaba ya da koda dokunmak gerekmez.

## Görsel eklemek
1. PNG'yi bu klasöre (`Art/UI`) at.
2. Inspector'da **Texture Type = Sprite (2D and UI)** yap, Apply.
3. Esneyecek görseller (panel, çerçeve, bar) için **Sprite Editor**'dan kenar (Border) ayarla.
4. `Resources/UI/UITheme` dosyasını seç, ilgili satırın **Sprite** alanına görseli sürükle.
   - Panel/çerçeve ise **Sprite Type = Sliced**.
   - İkon ise **Preserve Aspect** açık kalsın.
   - **Sprite Tint** çoğunlukla beyaz kalmalı.
5. Bitti. Play modundayken bile anında değişir.

Sprite alanı boş bırakılan satırlar gri kutu rengini (Fallback Color) kullanır.

## Yazı tipi değiştirmek (örn. Cinzel)
1. Font dosyasını projeye at → sağ tık → **Create > TextMeshPro > Font Asset**.
   Türkçe karakterler için Character Set'e `ÇçĞğİıÖöŞşÜü` eklenmeli.
2. UITheme'de ilgili yazı satırının **Font** alanına sürükle.

## Anahtarlar
| Anahtar | Nerede |
|---|---|
| DiceInHand / DiceInAir / DiceCracked | Sol üstteki zar ikonları (durumlara göre) |
| DiceSlotEmpty | Zar yuvası arka planı |
| DiceCrackTimer | Çatlak zarın kalan süre barı |
| EnemyBarBack / Fill / Trail | Düşman can barı |
| PanelBackground | HUD panelleri |
| DeathBackground | Ölüm ekranı |
| CurrencyIcon | Kader Kırıntısı ikonu |

Yerleşimi (boyut, konum) değiştirmek için `Prefabs/UI` altındaki prefabları düzenle.
Yeni anahtar gerekirse Emin'e söyle (kodda `UIKeys.cs`).
