using System.Collections;
using UnityEngine;

namespace PocketDungeon
{
    // Capturas da loja e de cada tipo de arma atacando: --capture-fidelity <pasta> --arsenal
    public sealed partial class PocketGame
    {
        IEnumerator ArsenalFilm(string folder)
        {
            const float dt = 1f / 30f;
            journal.gold = 5000; journal.arm = journal.shield = "";
            journal.armory = System.Array.Empty<string>();
            // Loja: uma foto por aba, com uma peça comprada para mostrar os três estados.
            OpenHub();
            for (int i = 0; i < 4; i++) yield return null;
            Still(folder, "arsenal_0_biblioteca");
            journal.arm = "1:Machado de Brasa"; journal.shield = "10:Escudo de Torre";
            journal.armory = new[] { journal.arm, journal.shield };
            foreach (int tab in new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 })
            {
                arsenalTab = tab; DrawArsenal();
                for (int i = 0; i < 3; i++) yield return null;
                Still(folder, $"arsenal_loja_{tab:00}");
            }
            journal.level = PocketTree.MaxLevel; journal.build = new[] { "mortal", "mortal:1", "bola", "bola:2", "raio", "sede" };
            journal.attributes = new[] { 14, 10, 0, 0, 8, 10, 0, 0 }; journal.attributesFree = 5;
            journal.books = new[] { "mortal", "mortal+", "bola", "bola+", "raio", "sede" };
            for (int c = 0; c < PocketTree.SchoolNames.Length; c++)
            {
                treeSchool = c; treeSelected = c == 0 ? "t:" + PocketTree.Index("mortal") : c == (int)PocketTree.School.Shadow ? "t:" + PocketTree.Index("servo") : "";
                DrawBuild();
                for (int i = 0; i < 3; i++) yield return null;
                Still(folder, c == 0 ? "arsenal_build" : $"arsenal_build_{c}");
            }
            DrawStatusPoints();
            for (int i = 0; i < 3; i++) yield return null;
            Still(folder, "arsenal_atributos");

            // Captura dedicada v27: Tela de escolha das 4 magias antes de entrar na dungeon
            journal.level = PocketTree.MaxLevel;
            journal.build = new[] { "mortal", "bola", "raio", "sede" };
            DrawSpellLoadout("Livro: A Cripta dos Ossos — confira sua build antes de entrar.", "Entrar na Dungeon", DrawHub, DrawHub);
            for (int i = 0; i < 3; i++) yield return null;
            Still(folder, "loadout_build");

            // Captura dedicada v27: HUD em combate na proporção 19,5:9 (iPhone deitado) + 16:9 com Interagir
            journal.arm = "0:Espada de Aço"; journal.shield = "10:Escudo de Torre";
            SpellScene(SpellBlade);
            SyncRunSpellSlots();
            ResetSpellSlotCooldowns();
            slotCdMax[1] = 14f; slotCd[1] = 5.4f; // mostra uma magia em recarga visível no arco
            missionPrompt = "";
            yield return CaptureWideHud(folder, "loadout_hud_19_5_9", 1950, 900);
            missionPrompt = "Alavanca da Cripta";
            BuildPlayUI();
            for (int i = 0; i < 3; i++) { SpellFrame(dt); yield return null; }
            Still(folder, "loadout_hud_16_9");

            // Chefe, recarga em relógio e faixa de passo.
            if (foes.Count > 0) foes[0].boss = true;
            journal.attributes = new[] { 12, 4, 0, 20, 0, 0, 0, 0 };
            DrawStatusPoints();
            for (int i = 0; i < 3; i++) yield return null;
            Still(folder, "arsenal_atributos_barras");
            BuildPlayUI();
            for (int i = 0; i < 3; i++) { SpellFrame(dt); DrawPlayStatus(); yield return null; }
            Still(folder, "hud_chefe");
            missionPrompt = "";
            journal.attributes = new int[PocketTree.AttrCount];

            for (int kind = 0; kind < 10; kind++)
            {
                var ware = Wares.Find(w => w.kind == kind && w.tier == 1);
                journal.arm = ware.id;
                journal.shield = "10:" + (kind % 2 == 0 ? "Broquel" : "Égide Espelhada");
                SpellScene(0);
                spellClock = 0;
                if (Arm.ranged) { hero.rotation = Quaternion.LookRotation(forward = Vector3.right); }
                else { forward = Vector3.right; hero.rotation = Quaternion.LookRotation(forward); }
                foreach (var f in foes) if (f.body) Destroy(f.body.gameObject);
                foes.Clear();
                float far = Arm.ranged ? 4.2f : Arm.reach * .72f;
                var at = hero.position;
                foreach (var spot in new[] { new Vector3(far, 0, 0), new Vector3(far + .5f, 0, 1.3f), new Vector3(far + .3f, 0, -1.3f) })
                {
                    Spawn("guerreiro", at + spot);
                    var f = foes[foes.Count - 1];
                    f.stun = 9; f.rest = 99; f.emerge = 0; f.hp = f.max = 9999;
                    f.body.rotation = Quaternion.LookRotation(Vector3.left);
                }
                combo = 2;
                for (int i = 0; i < 6; i++) { SpellFrame(dt); yield return null; }
                PlayWeaponAttackAnimation((ArmKind)kind, combo, 1f, .52f, .20f);
                for (int i = 0; i < 6; i++) { SpellFrame(dt); yield return null; }
                forward = Vector3.right;
                if (kind == (int)ArmKind.Wand)
                {
                    // Varinha dispara em cadência rápida: mostra projétil vivo no ar + explosão do disparo anterior + rastro e clarão, em zoom normal.
                    combo = 1; HeroHit(); hitStop = 0;
                    for (int i = 0; i < 3; i++) { SpellFrame(dt); yield return null; }
                    Still(folder, $"arsenal_golpe_{kind}_voo");
                    combo = 2; HeroHit(); hitStop = 0;
                    for (int i = 0; i < 3; i++) { SpellFrame(dt); yield return null; }
                    Still(folder, $"arsenal_golpe_{kind}");
                }
                else if (kind == (int)ArmKind.Staff)
                {
                    HeroHit(); hitStop = 0;
                    SpellFrame(dt); yield return null;
                    Still(folder, $"arsenal_golpe_{kind}_voo");
                    for (int i = 0; i < 4; i++) { SpellFrame(dt); yield return null; }
                    Still(folder, $"arsenal_golpe_{kind}");
                }
                else if (kind == (int)ArmKind.Bow)
                {
                    HeroHit(); hitStop = 0;
                    for (int i = 0; i < 3; i++) { SpellFrame(dt); yield return null; }
                    Still(folder, $"arsenal_golpe_{kind}_voo");
                    for (int i = 0; i < 2; i++) { SpellFrame(dt); yield return null; }
                    Still(folder, $"arsenal_golpe_{kind}");
                }
                else
                {
                    HeroHit(); hitStop = 0;
                    for (int i = 0; i < 2; i++) { SpellFrame(dt); yield return null; }
                    Still(folder, $"arsenal_golpe_{kind}");
                }
            }

            // Sequência quadro a quadro dos golpes de martelo, lança e alabarda.
            foreach (int kind in new[] { 2, 4, 5 })
                for (int step = 0; step < 3; step++)
                {
                    journal.arm = Wares.Find(w => w.kind == kind && w.tier == 1).id; journal.shield = "";
                    SpellScene(0); spellClock = 0;
                    forward = Vector3.right; hero.rotation = Quaternion.LookRotation(forward);
                    foreach (var f in foes) if (f.body) Destroy(f.body.gameObject);
                    foes.Clear();
                    for (int i = 0; i < 8; i++) { SpellFrame(dt); yield return null; }
                    var (hit, total) = AttackBeat((ArmKind)kind, step);
                    PlayWeaponAttackAnimation((ArmKind)kind, step, 1f, total, hit);
                    for (int i = 1; i <= 8; i++)
                    {
                        float until = i <= 5 ? hit * i / 5f : hit + (total - hit) * (i - 5) / 3.2f;
                        while (heroPose.active && heroPose.U < (i <= 5 ? i / 5f : 1f + (i - 5) / 3.2f) - .02f) { SpellFrame(dt * .5f); yield return null; }
                        ClearUI(); view.fieldOfView = 40;
                        view.transform.position = hero.position + new Vector3(.7f, 4.2f, -6.4f);
                        view.transform.LookAt(hero.position + new Vector3(.5f, .9f, 0));
                        Still(folder, $"seq_{kind}_{step}_{i}");
                    }
                }

            // Captura dedicada: Arco com Espada de Brasa (flecha 3D em chamas, horizontal, sem orbe, cravando e queimando)
            journal.arm = "6:Arco Dourado"; journal.shield = "";
            SpellScene(SpellBlade);
            forward = Vector3.right; hero.rotation = Quaternion.LookRotation(forward);
            foreach (var f in foes) if (f.body) Destroy(f.body.gameObject);
            foes.Clear();
            Spawn("guerreiro", hero.position + new Vector3(4.6f, 0, 0));
            foes[0].stun = 9; foes[0].rest = 99; foes[0].emerge = 0; foes[0].hp = foes[0].max = 9999;
            foes[0].body.rotation = Quaternion.LookRotation(Vector3.left);
            for (int i = 0; i < 6; i++) { SpellFrame(dt); yield return null; }
            PlayWeaponAttackAnimation(ArmKind.Bow, 0, 1f, .52f, .22f);
            for (int i = 0; i < 5; i++) { SpellFrame(dt); yield return null; }
            combo = 0; HeroHit(); hitStop = 0;
            for (int i = 0; i < 3; i++) { SpellFrame(dt); yield return null; }
            Still(folder, "arsenal_arco_brasa_voo");
            for (int i = 0; i < 6; i++) { SpellFrame(dt); yield return null; }
            Still(folder, "arsenal_arco_brasa_impacto");

            // Grimórios de Sombra: os quatro poderes e o Servo Sombrio
            journal.arm = "7:Cajado Astral"; journal.shield = "";
            journal.attributes = new[] { 0, 6, 16, 10, 0, 0, 0, 25 };
            journal.build = new[] { "toque", "maldicao", "passo", "servo" };
            SpellScene(0);
            forward = Vector3.right; hero.rotation = Quaternion.LookRotation(forward);
            foreach (var f in foes) if (f.body) Destroy(f.body.gameObject);
            foes.Clear();
            foreach (var x in new[] { 3.5f, 5.8f })
            {
                Spawn("guerreiro", hero.position + new Vector3(x, 0, 0));
                var f = foes[foes.Count - 1];
                f.stun = 9; f.rest = 99; f.emerge = 0; f.hp = f.max = 9999;
                f.body.rotation = Quaternion.LookRotation(Vector3.left);
            }
            SyncRunSpellSlots(); ResetSpellSlotCooldowns(); ResetPassive();
            for (int i = 0; i < 8; i++) { SpellFrame(dt); UpdatePassive(dt); yield return null; }
            Still(folder, "arsenal_sombra_hud");
            for (int slot = 0; slot < 4; slot++)
            {
                ResetSpellSlotCooldowns();
                CastSpellSlot(slot, Vector3.zero);
                for (int i = 0; i < 5; i++) { SpellFrame(dt); UpdatePassive(dt); yield return null; }
                Still(folder, $"arsenal_sombra_{slot}");
            }
            journal.attributes = new int[PocketTree.AttrCount]; journal.build = System.Array.Empty<string>(); ResetPassive();
            // O herói da Biblioteca de perto, com cada tipo na mão.
            for (int kind = 0; kind < 10; kind++)
            {
                journal.arm = Wares.Find(w => w.kind == kind && w.tier == 1).id;
                journal.shield = "10:Escudo de Torre";
                OpenHub(); ClearUI();
                for (int i = 0; i < 3; i++) yield return null;
                var at = hubHero.position + Vector3.up * .95f;
                view.fieldOfView = 30;
                view.transform.position = at + hubHero.rotation * new Vector3(-.7f, 2.3f, -3.6f);
                view.transform.LookAt(at);
                Still(folder, $"arsenal_mao_{kind}");
            }
            // Guardiã: Biblioteca e dungeon com arma na mão
            journal.heroine = true;
            foreach (int kind in new[] { 0, 6, 7 })
            {
                journal.arm = Wares.Find(w => w.kind == kind && w.tier == 1).id;
                journal.shield = "10:Escudo de Torre";
                OpenHub(); ClearUI();
                for (int i = 0; i < 3; i++) yield return null;
                var at = hubHero.position + Vector3.up * .95f;
                view.fieldOfView = 30;
                view.transform.position = at + hubHero.rotation * new Vector3(-.7f, 1.2f, -3.6f);
                view.transform.LookAt(at);
                Still(folder, $"arsenal_guardia_{kind}");
                SpellScene(0);
                forward = Vector3.right; hero.rotation = Quaternion.LookRotation(forward);
                for (int i = 0; i < 4; i++) { SpellFrame(dt); yield return null; }
                PlayWeaponAttackAnimation((ArmKind)kind, 0, 1f, .52f, .20f);
                for (int i = 0; i < 5; i++) { SpellFrame(dt); yield return null; }
                Still(folder, $"arsenal_guardia_golpe_{kind}");
            }
            OpenHub();
            for (int i = 0; i < 4; i++) yield return null;
            Still(folder, "arsenal_guardia_tela");
            journal.heroine = false;

            // Marcas de chão: cada textura solta e os efeitos em cena.
            foreach (var mark in new[] { CrackTex(), ImpactTex(), ShardTex(), ThornTex(), SurgeTex(), AreaTex(), FlameTex(), FrostTex(), SwirlTex(), HexTex(), SlashTex(), LaurelTex(), PoolTex() })
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, mark.name + ".png"), mark.EncodeToPNG());
            journal.arm = "0:Espada de Aço"; journal.shield = "";
            var scenes = new (string name, int frames, System.Action act)[]
            {
                ("entrada", 9, () => TriggerEnemyEntrance(foes[2])),
                ("aura", 60, () => TriggerEnemyEntrance(foes[2])),
                ("fase", 8, () => { foes[2].boss = true; TriggerBossPhaseVfx(foes[2]); }),
                ("morte", 9, () => { foes[2].boss = true; VfxDramaticDeath(foes[2]); }),
                ("area", 14, () => Schedule(hero.position + forward * 2.5f, forward, 2.6f, 0, .6f, 1f, true, false)),
                ("corte", 4, () => CastPower("mortal", 0, Hdr("C79C6E"))),
                ("fogo", 8, () => CastPower("coluna", 0, Hdr("FF8A3D"))),
                ("gelo", 6, () => CastPower("nova", 0, Hdr("9ADCFF"))),
                ("escudo", 5, () => CastPower("refletir", 0, Hdr("CFE6FF"))),
                ("arcano", 5, () => CastPower("explosao", 0, Hdr("C79BEA"))),
                ("louros", 12, () => ShowRewardFx()),
            };
            foreach (var scene in scenes)
            {
                SpellScene(0);
                ResetTreePowers();
                for (int i = 0; i < 40; i++) { SpellFrame(dt); UpdateTreePowers(dt); yield return null; }
                scene.act();
                for (int i = 0; i < scene.frames; i++) { SpellFrame(dt); UpdateTreePowers(dt); yield return null; }
                Still(folder, "chao_" + scene.name);
            }
            // Habilidades 3D: cada uma em dois ou três momentos.
            journal.arm = "7:Cajado Astral"; journal.shield = "";
            foreach (var (id, path, shots) in new[] {
                ("bola", 0, new[] { 7, 12, 22 }), ("pirobola", 2, new[] { 10, 22, 50 }), ("meteoro", 0, new[] { 31, 36, 42 }),
                ("coluna", 0, new[] { 14, 22, 34 }), ("nevasca", 2, new[] { 25, 55, 90 }), ("nova", 0, new[] { 6, 14, 40 }),
                ("choque", 0, new[] { 4, 10, 20 }), ("lanca", 1, new[] { 6, 11, 18 }), ("toque", 2, new[] { 7, 14, 30 }),
                ("misseis", 0, new[] { 8, 15, 24 }), ("orbe", 0, new[] { 12, 30, 50 }), ("explosao", 0, new[] { 3, 8, 14 }),
                ("raio", 2, new[] { 2, 5, 8 }), ("barreira", 0, new[] { 8, 30, 60 }), ("escudoterra", 0, new[] { 8, 30, 60 }),
                ("muralha", 0, new[] { 8, 30, 60 }), ("refletir", 0, new[] { 8, 30, 60 }) })
            {
                SpellScene(0); ResetTreePowers(); barrier = 0; spellClock = 0;
                foreach (var f in foes) if (f.body) Destroy(f.body.gameObject);
                foes.Clear();
                forward = Vector3.right; hero.rotation = Quaternion.LookRotation(forward);
                foreach (var offset in new[] { new Vector3(4.2f, 0, 0), new Vector3(5.8f, 0, 1.3f), new Vector3(6.4f, 0, -1.1f) })
                {
                    Spawn("guerreiro", hero.position + offset);
                    var f = foes[foes.Count - 1];
                    f.stun = 30; f.rest = 99; f.emerge = 0; f.hp = f.max = 999999;
                    f.body.rotation = Quaternion.LookRotation(Vector3.left);
                }
                for (int i = 0; i < 40; i++) { SpellFrame(dt); yield return null; }
                CastPower(id, path, Hdr("FFE57A"));
                int frame = 0;
                for (int n = 0; n < shots.Length; n++)
                {
                    for (; frame < shots[n]; frame++) { SpellFrame(dt); yield return null; }
                    Still(folder, $"fx_{id}_{n}");
                }
            }
            ResetTreePowers(); barrier = 0;
            view.targetTexture = null;
            Debug.Log("POCKET ARSENAL OK");
            Application.Quit();
        }

        IEnumerator CaptureWideHud(string folder, string name, int w, int h)
        {
            var prevRt = view.targetTexture;
            var wideRt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            wideRt.Create();
            view.targetTexture = wideRt;
            view.Render();
            Canvas.ForceUpdateCanvases();
            BuildPlayUI();
            for (int i = 0; i < 4; i++) { SpellFrame(1f / 30f); yield return null; }
            RefreshPopups();
            Canvas.ForceUpdateCanvases();
            view.Render();
            var prevActive = RenderTexture.active;
            RenderTexture.active = wideRt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prevActive;
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
            Destroy(tex);
            view.targetTexture = prevRt;
            wideRt.Release();
            Destroy(wideRt);
        }
    }
}
