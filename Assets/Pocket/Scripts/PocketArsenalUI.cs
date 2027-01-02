using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace PocketDungeon
{
    // Tela do Arsenal: tudo à venda desde o começo, pago com o ouro do jogo.
    public sealed partial class PocketGame
    {
        int arsenalTab;
        readonly Dictionary<string, Texture2D> wareShots = new();

        static readonly string[] ArsenalTabs =
            { "Espada", "Machado", "Martelo", "Adagas", "Lança", "Alabarda", "Arco", "Cajado", "Varinha", "Punhos", "Escudos" };

        static readonly string[,] TalentTexts =
        {
            {"Golpes queimam ou congelam, em turnos.","O orbe alterna fogo e gelo.","A esquiva deixa um rastro de fogo.","Puxa os inimigos e explode duas vezes."},
            {"O 3º golpe solta um projétil que atravessa.","Uma seta longa que atravessa todos.","Cada 3ª magia ecoa em área.","Puxa, atordoa e desaba a fenda."},
            {"Golpes envenenam; o 3º prende em raízes.","Raízes prendem e queimam o grupo.","A esquiva dá um pequeno escudo.","Seis raízes venenosas e cura."},
            {"O 3º golpe cura com um clarão.","Martelo de luz que também cura.","A Guarda gera barreira.","Seis segundos mais rápido e curando."},
            {"Mais crítico pelas costas; o 3º arremessa 3 adagas.","Salta até o inimigo e golpeia.","Críticos curam; após esquivar, golpe crítico.","Doze cortes em volta."},
        };

        public void DrawArsenal()
        {
            ClearUI();
            Frost();
            var root = Stage("arsenal", out float w, out float h);
            BackButton(root, DrawHub);
            Label("ARSENAL", root, 176, 20, 400, 50, 34, parchment, true);
            Purse(root, w - 200, 14);
            Tabs("armas", root, 0, 96, w, 70, ArsenalTabs, arsenalTab, i => { arsenalTab = i; scrollSpots.Remove("arsenal"); DrawArsenal(); }, 158);

            string about = arsenalTab < ShieldTab
                ? $"{ArmTypes[arsenalTab].text}  {(ArmTypes[arsenalTab].oneHand ? "Uma mão: aceita escudo." : "Duas mãos: sem escudo.")}"
                : AllowsShield(journal.arm) ? "Só com arma de uma mão (espada, machado ou varinha). Concede Vida e defesa." : "Arma de duas mãos: o escudo fica guardado, sem bônus.";
            Fit(Label(about, root, 6, 174, w - 12, 32, 19, SoftInk), 13);

            var list = Wares.Where(x => x.kind == arsenalTab).ToList();
            if (arsenalTab == 0) list.Insert(0, null); // a arma do equipamento, de graça
            const float gap = 14, listY = 214;
            int columns = w > 1700 ? 5 : w > 1400 ? 4 : 3, rows = (list.Count + columns - 1) / columns;
            float room = h - listY, width = (w - 14 - gap * (columns - 1)) / columns;
            float height = rows == 1 ? Mathf.Min(room, 500) : 430, photoH = height - 218;
            var grid = ScrollArea("arsenal", root, 0, listY, w, room, w, rows * (height + gap) - gap);
            for (int i = 0; i < list.Count; i++)
            {
                var ware = list[i];
                bool owned = ware == null || OwnsWare(ware);
                bool equipped = ware == null ? string.IsNullOrEmpty(journal.arm) : EquippedWare(ware) == ware.id;
                var body = CardBox(grid, i % columns * (width + gap), i / columns * (height + gap), width, height, equipped).transform;
                var frame = Fill(body, 12, 12, width - 24, photoH, new Color(.11f, .085f, .15f, 1), 0, 1, Card);
                var picture = ware == null ? null : WareShot(ware);
                if (picture)
                {
                    float wide = Mathf.Min(width - 32, (photoH - 8) * picture.width / picture.height), tall = wide * picture.height / picture.width;
                    var raw = R("Foto", frame.transform, (width - 24 - wide) * .5f, (photoH - tall) * .5f, wide, tall).gameObject.AddComponent<RawImage>();
                    raw.texture = picture; raw.raycastTarget = false;
                }
                else Fill(frame.transform, (width - 24) * .5f - 48, photoH * .5f - 48, 96, 96, golden, 0, 1, SwordIcon).preserveAspect = true;
                Fit(Label(ware?.name ?? "Espada do herói", body, 12, photoH + 16, width - 24, 32, 22, parchment, true, true), 14);
                Fit(Label(WareStatsSummary(ware), body, 12, photoH + 48, width - 24, 66, 17, SoftInk, false, true), 12);

                void Use()
                {
                    if (ware == null) { journal.arm = ""; journal.Write(); RefreshHeroWeapons(); }
                    else if (OwnsWare(ware)) EquipWare(ware);
                    else BuyWare(ware);
                    DrawArsenal();
                }
                float by = height - Touch - 12, bw = width - 24;
                if (equipped)
                {
                    bool off = ware != null && ware.kind >= ShieldTab; // só o escudo pode ser tirado
                    Secondary(off ? "Equipado · tirar" : "Equipado", body, 12, by, bw, Touch, Use, 21, CheckIcon, off, Ink("6FE0E6"));
                }
                else if (owned) Primary("Equipar", body, 12, by, bw, Touch, Use, Ink("3F7FC4"), 24);
                else
                {
                    int price = WarePrice(ware);
                    bool rich = journal.gold >= price;
                    var buy = Primary(price == 0 ? "Pegar · grátis" : $"Comprar · {price}", body, 12, by, bw, Touch, Use, size: 22, icon: price == 0 ? null : CoinIcon, on: rich);
                    if (!rich) buy.GetComponentInChildren<Text>().color = Warn;
                }
            }
        }

        void Purse(Transform parent, float x, float y)
        {
            var purse = Chip(parent, x, y, 200, 56, CoinIcon, Ink("7A4E08"), $"{journal.gold} ouro", 23, Dark);
            purse.GetComponent<Image>().color = GoldFill;
            Plain(purse.GetComponentInChildren<Text>());
        }

        // Foto do modelo, tirada uma vez e guardada.
        Texture2D WareShot(Ware ware)
        {
            if (wareShots.TryGetValue(ware.id, out var cached) && cached) return cached;
            var stage = new GameObject("Vitrine").transform;
            stage.position = new Vector3(0, -500, 0);
            var item = BuildWare(ware, stage);
            if (!item) { Destroy(stage.gameObject); return null; }
            bool shield = ware.kind == ShieldTab;
            var bounds = LocalBounds(item, stage);
            var pivot = new GameObject("Giro").transform;
            pivot.SetParent(stage, false);
            item.SetParent(pivot, false);
            item.localPosition = -bounds.center;
            // A face mais larga vira para a câmera e a peça fica na diagonal.
            float turn = bounds.size.x >= bounds.size.z ? 0 : 90;
            pivot.localRotation = shield ? Quaternion.Euler(0, turn + 200, 0) : Quaternion.Euler(0, 0, -38) * Quaternion.Euler(0, turn, 0);

            // O arco vem deitado: o lado mais comprido sobe e o mais fino aponta para a câmera.
            if (ware.kind == (int)ArmKind.Bow)
            {
                var size = bounds.size;
                int thin = 0, tallest = 0;
                for (int i = 1; i < 3; i++) { if (size[i] < size[thin]) thin = i; if (size[i] > size[tallest]) tallest = i; }
                Vector3 depth = Vector3.zero, up = Vector3.zero; depth[thin] = 1; up[tallest] = 1;
                pivot.localRotation = Quaternion.Euler(0, 0, -38) * Quaternion.Inverse(Quaternion.LookRotation(depth, up));
            }

            var eye = new GameObject("Lente").AddComponent<Camera>();
            eye.transform.SetParent(stage, false);
            eye.transform.localPosition = new Vector3(0, 0, -20);
            eye.orthographic = true;
            float tall = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            eye.orthographicSize = tall * (shield ? .62f : .47f);
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = new Color(.11f, .085f, .15f, 1);
            eye.nearClipPlane = 1; eye.farClipPlane = 40;
            var lamp = new GameObject("LuzVitrine").AddComponent<Light>();
            lamp.transform.SetParent(stage, false);
            lamp.transform.localPosition = new Vector3(-1.5f, 1.5f, -3);
            lamp.type = LightType.Point; lamp.range = 12; lamp.intensity = 14;

            var target = RenderTexture.GetTemporary(480, 380, 24, RenderTextureFormat.ARGB32);
            var fog = RenderSettings.fog; RenderSettings.fog = false;
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            if (RenderPipeline.SupportsRenderRequest(eye, request)) RenderPipeline.SubmitRenderRequest(eye, request);
            RenderSettings.fog = fog;
            var before = RenderTexture.active;
            RenderTexture.active = target;
            var shot = new Texture2D(480, 380, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0, 0, 480, 380), 0, 0);
            shot.Apply();
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(target);
            eye.enabled = false;
            stage.gameObject.SetActive(false);
            Destroy(stage.gameObject);
            return wareShots[ware.id] = shot;
        }
    }
}
