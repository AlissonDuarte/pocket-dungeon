using System.Collections;
using UnityEngine;

namespace PocketDungeon
{
    // Capturas das magias em combate encenado: --capture-fidelity <pasta> --magias
    public sealed partial class PocketGame
    {
        void SpellFrame(float dt)
        {
            UpdateProgress(0); UpdateFoes(dt); AnimateFoes(dt); UpdateHazards(dt);
            UpdateV16Vfx(dt); UpdateStatusVfx(dt); UpdateSpells(dt); UpdateArsenal(dt); AnimatePresentation(dt);
            CameraFollow(false); DrawPlayStatus();
        }

        void SpellScene(int chosen)
        {
            captureMode = true;
            OpenBook(0);
            for (int a = 0; a < book.areas.Length; a++) cleared.Add(a);
            EnterZone(1);
            foreach (var old in foes) if (old.body) Destroy(old.body.gameObject);
            foes.Clear(); strikes.Clear();
            var arena = hero.position;
            hero.position = Move(arena, new Vector3(0, 0, -1f));
            // Na brasa o herói luta de lado, para a lâmina aparecer.
            forward = chosen == SpellBlade ? Vector3.right : Vector3.forward; hero.rotation = Quaternion.LookRotation(forward);
            var spots = chosen == SpellStorm
                ? new[] { new Vector3(-4f, 0, 1.5f), new Vector3(-1.4f, 0, 3f), new Vector3(1.6f, 0, 3.2f), new Vector3(4.2f, 0, 1.2f), new Vector3(3f, 0, -2f) }
                : chosen == SpellBlade ? new[] { new Vector3(1.65f, 0, 0f), new Vector3(1.25f, 0, -1.25f), new Vector3(1.25f, 0, 1.25f) }
                : new[] { new Vector3(-1.5f, 0, .6f), new Vector3(0f, 0, 1.1f), new Vector3(1.6f, 0, .5f) };
            string[] kinds = { "guerreiro", "mago", "carcereiro" };
            for (int i = 0; i < spots.Length; i++)
            {
                Spawn(kinds[i % 3], arena + spots[i]);
                var f = foes[foes.Count - 1];
                f.stun = .001f; f.rest = 99; f.emerge = 0; f.hp = f.max = 9999;
                f.body.rotation = Quaternion.LookRotation(Flat(hero.position - f.body.position));
            }
            spell = chosen; spellClock = chosen == SpellStorm ? .7f : .2f;
            health = maxHealth * .5f;
            CameraFollow(true);
        }

        IEnumerator SpellFilm(string folder)
        {
            const float dt = 1f / 30f;
            OpenBook(0); OfferSpells();
            for (int i = 0; i < 4; i++) yield return null;
            Still(folder, "magia_0_escolha");

            string[] names = { "", "brasa", "tempestade", "solo" };
            int[][] shots = { null, new[] { 25, 50, 62 }, new[] { 17, 27, 33 }, new[] { 14, 45, 100 } };
            for (int chosen = 1; chosen <= 3; chosen++)
            {
                SpellScene(chosen);
                int still = 0;
                for (int frame = 0; frame <= shots[chosen][2]; frame++)
                {
                    foreach (var f in foes) f.stun = 1f;
                    if (chosen == SpellBlade && frame % 24 == 24 - 3) { combo = frame / 24 % 3; PlayHero(combo == 0 ? "Attack_A" : combo == 1 ? "Attack_B" : "Attack_C", 1.35f, true); }
                    if (chosen == SpellBlade && frame % 24 == 0 && frame > 0) HeroHit();
                    hitStop = 0;
                    SpellFrame(dt);
                    yield return null;
                    if (frame == shots[chosen][still])
                    {
                        Still(folder, $"magia_{chosen}_{names[chosen]}_{++still}");
                        // A mesma cena de perto.
                        var home = view.transform.position;
                        view.transform.position += view.transform.forward * Vector3.Distance(home, hero.position) * .5f;
                        Still(folder, $"magia_{chosen}_{names[chosen]}_{still}_perto");
                        view.transform.position = home;
                        if (still == 3) break;
                    }
                }
            }
            view.targetTexture = null;
            Debug.Log("POCKET SPELLS OK");
            Application.Quit();
        }
    }
}
