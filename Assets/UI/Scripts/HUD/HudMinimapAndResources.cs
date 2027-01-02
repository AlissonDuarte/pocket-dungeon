using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon.Hud
{
    public sealed class HudMinimapAndResources : HudModule
    {
        public RectTransform ring, window, content;
        public RawImage map;
        public Image hero;
        public Image[] pins;
        public Sprite chestPin, bossPin;
        public TMP_Text gold, crystals;
        int used;

        void OnEnable() { HudEvents.Gold.Listen(SetGold); HudEvents.Crystals.Listen(SetCrystals); }
        void OnDisable() { HudEvents.Gold.Ignore(SetGold); HudEvents.Crystals.Ignore(SetCrystals); }
        void SetGold(int v) => gold.SetText("{0} Ouro", v);
        void SetCrystals(int v) => crystals.SetText("{0} Cristais", v);

        public void SetMap(Texture texture) { map.texture = texture; map.enabled = texture; }
        // uv: posição do herói no mapa (0..1). O mapa corre por baixo e o herói fica no centro.
        public void Center(Vector2 uv) => content.anchoredPosition = (new Vector2(.5f, .5f) - uv) * content.rect.size;
        public void BeginPins() => used = 0;
        public void Pin(Vector2 uv, bool boss)
        {
            if (used >= pins.Length) return;
            var pin = pins[used++];
            if (!pin.enabled) pin.enabled = true;
            pin.sprite = boss ? bossPin : chestPin;
            pin.rectTransform.anchorMin = pin.rectTransform.anchorMax = uv;
            pin.rectTransform.anchoredPosition = Vector2.zero;
        }
        public void EndPins() { for (int i = used; i < pins.Length; i++) pins[i].enabled = false; }
    }
}
