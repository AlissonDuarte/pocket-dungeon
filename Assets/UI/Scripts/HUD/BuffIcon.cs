using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon.Hud
{
    public sealed class BuffIcon : MonoBehaviour
    {
        public Image border, back, icon;
        public TMP_Text stacks;
        int shown = -1;

        public void Show(HudBuff buff)
        {
            bool on = buff.icon;
            if (gameObject.activeSelf != on) gameObject.SetActive(on);
            if (!on) return;
            border.enabled = back.enabled = !buff.painted;
            border.color = buff.color;
            back.color = Color.Lerp(buff.color, Color.black, .72f);
            icon.sprite = buff.icon;
            float inset = buff.painted ? 0 : 10;
            icon.rectTransform.offsetMin = new Vector2(inset, inset); icon.rectTransform.offsetMax = new Vector2(-inset, -inset);
            if (shown == buff.stacks) return;
            shown = buff.stacks;
            stacks.enabled = shown > 0;
            if (shown > 0) stacks.SetText("{0}", shown);
        }
    }
}
