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
            { "Espada", "Machado", "Martelo", "Adagas", "Lança", "Alabarda", "Arco", "Cajado", "Varinha", "Punhos", "Escudos", "Grimórios" };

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
            ClearUI(); var body = Panel(1160, 726);
            Label("Arsenal", body, 36, 16, 500, 50, 36, parchment, true);
            Label($"Ouro  {journal.gold}", body, 920, 22, 204, 38, 24, golden, true);
            for (int i = 0; i < ArsenalTabs.Length; i++)
            {
                int id = i;
                Color tab = arsenalTab == i ? new Color(1.22f, 1.05f, 1.18f, 1f) : new Color(.72f, .68f, .8f, .9f);
                UI(ArsenalTabs[i], body, 36 + i % 6 * 182, 76 + i / 6 * 48, 176, 42, () => { arsenalTab = id; DrawArsenal(); }, tab, 17);
            }

            if (arsenalTab < ShieldTab)
            {
                var type = ArmTypes[arsenalTab];
                Label($"{type.text}  {(type.oneHand ? "Uma mão: aceita escudo." : "Duas mãos: sem escudo.")}", body, 38, 178, 1090, 30, 18, parchment);
            }
            else if (arsenalTab == ShieldTab)
                Label("Só com arma de uma mão (espada, machado, martelo ou varinha). Toque de novo para tirar.", body, 38, 178, 1090, 30, 18, parchment);
            else
                Label("Passivos permanentes. Um por partida. Toque de novo para tirar.", body, 38, 178, 1090, 30, 18, parchment);

            var list = Wares.Where(w => w.kind == arsenalTab).ToList();
            if (arsenalTab == 0) list.Insert(0, null); // a arma do equipamento, de graça
            bool books = arsenalTab == GrimoireTab;
            int columns = books ? 3 : 4;
            float width = books ? 354 : 262, height = books ? 190 : 376;
            for (int i = 0; i < list.Count; i++)
            {
                var ware = list[i];
                float x = 36 + i % columns * (width + 12), y = 218 + i / columns * (height + 12);
                var card = Fill(body, x, y, width, height, new Color(.17f, .13f, .22f, .97f));
                bool owned = ware == null || OwnsWare(ware);
                bool equipped = ware == null ? string.IsNullOrEmpty(journal.arm) : EquippedWare(ware) == ware.id;
                if (equipped) Fill(card.transform, 0, 0, width, 6, golden);
                float textY = 14;
                if (!books)
                {
                    var picture = ware == null ? null : WareShot(ware);
                    if (picture)
                    {
                        var raw = R("Foto", card.transform, 11, 14, 240, 190).gameObject.AddComponent<RawImage>();
                        raw.texture = picture; raw.raycastTarget = false;
                    }
                    else Label("Arma do\nequipamento", card.transform, 11, 14, 240, 190, 24, golden, true, true);
                    textY = 212;
                }
                else Fill(card.transform, 14, 18, 6, 56, Ink(ware.tint));
                Label(ware?.name ?? "Espada do herói", card.transform, books ? 30 : 12, textY, width - 24, 30, 20, parchment, true, !books);
                string info = ware == null ? "Segue o visual da peça equipada."
                    : ware.text ?? (ware.tier == 0 ? "Dano base do tipo." : $"+{ware.tier * 5}% de dano.");
                Label(info, card.transform, books ? 30 : 12, textY + 34, width - (books ? 44 : 24), 62, 16, new Color(.82f, .78f, .9f), false, !books);

                string action = equipped ? (ware != null && ware.kind >= ShieldTab ? "Equipado · tirar" : "Equipado")
                    : owned ? "Equipar" : WarePrice(ware) == 0 ? "Pegar · grátis" : $"Comprar · {ware.price} ouro";
                var button = UI(action, card.transform, 12, height - 58, width - 24, 46, () =>
                {
                    if (ware == null) { journal.arm = ""; journal.Write(); RefreshHeroWeapons(); }
                    else if (OwnsWare(ware)) EquipWare(ware);
                    else BuyWare(ware);
                    DrawArsenal();
                }, size: 17);
                button.interactable = owned || journal.gold >= WarePrice(ware);
            }
            if (arsenalTab == ShieldTab && !AllowsShield(journal.arm))
                Label("Arma de duas mãos: o escudo fica guardado, sem bônus.", body, 36, 620, 800, 30, 18, golden);
            UI("Voltar", body, 36, 662, 190, 46, DrawHub, size: 18);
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
