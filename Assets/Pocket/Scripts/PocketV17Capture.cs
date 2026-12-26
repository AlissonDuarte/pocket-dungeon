using System.Collections;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    // v17 stills: showcase all 16 Hi3D models directly in the Crypt and the Swamp (gameplay view + close-ups).
    public sealed partial class PocketGame
    {
        IEnumerator V17Film(string folder)
        {
            void FreezeFoes()
            {
                foreach (var f in foes)
                {
                    f.stun = 99f;
                    f.body.rotation = Quaternion.LookRotation(Vector3.back);
                }
            }

            // ---------- BOOK 0: CRYPT ----------
            OpenBook(0); for (int a = 0; a < book.areas.Length; a++) cleared.Add(a);
            touchMove = Vector2.zero;
            yield return Film(6);

            // Crypt lineup in Guard Room (carcereiro, rei, rato, morcego, escaravelho_vela, fantasma_aprendiz)
            EnterZone(1);
            foreach (var old in foes) if (old.body) Destroy(old.body.gameObject);
            foes.Clear();
            Vector3 cSpot = hero.position;
            Spawn("rei", cSpot + new Vector3(-2.6f, 0f, 1.8f), boss: true);
            Spawn("carcereiro", cSpot + new Vector3(0.0f, 0f, 1.9f));
            Spawn("rato", cSpot + new Vector3(2.4f, 0f, 1.2f));
            Spawn("morcego", cSpot + new Vector3(3.1f, 0f, 2.4f));
            FreezeFoes();

            // Place fantasma_aprendiz and escaravelho_vela right beside them for the showcase
            var ghostShow = NativeModel("hi3d/npc_aprendiz", cSpot + new Vector3(-3.0f, 0.25f, -0.4f), world, 1.15f, 180f);
            if (ghostShow && SetupCharacterAnim(ghostShow)) PlayChar(ghostShow.transform, "Idle_A", 1f);
            var beetleShow = Model("hi3d/fauna_escaravelho", cSpot + new Vector3(1.4f, 0f, -0.7f), world, 0.72f, 160f);
            if (beetleShow)
            {
                var flame = Primitive(PrimitiveType.Sphere, "Lume", cSpot + new Vector3(1.4f, 0.72f, -0.7f), Vector3.one * 0.13f, Ink("FFC966"), world);
                flame.GetComponent<Renderer>().sharedMaterial = FlameMaterial();
            }

            hero.position = cSpot + new Vector3(0f, 0f, -2.5f);
            forward = Vector3.forward;
            hero.rotation = Quaternion.LookRotation(forward);
            CameraFollow(true);
            yield return Film(14);
            Still(folder, "cripta_gameplay");

            // Close-up of Crypt models (move camera closer, HUD hidden)
            canvas.enabled = false;
            Vector3 savedCam = view.transform.position;
            view.transform.position = Vector3.Lerp(savedCam, cSpot + Vector3.up * 1.1f, 0.42f);
            Still(folder, "cripta_close");
            view.transform.position = savedCam;
            canvas.enabled = true;

            // ---------- BOOK 1: SWAMP ----------
            OpenBook(1); for (int a = 0; a < book.areas.Length; a++) cleared.Add(a);
            touchMove = Vector2.zero;
            yield return Film(6);

            // Swamp lineup 1: Boss & Elites & Rigged Witches (sapo_rei, lodao, bruxa_lodo, bruxa)
            Vector3 sSpot = ZoneCenter(0);
            foreach (var old in foes) if (old.body) Destroy(old.body.gameObject);
            foes.Clear();
            Spawn("sapo_rei", sSpot + new Vector3(-2.6f, 0f, 1.9f), boss: true);
            Spawn("lodao", sSpot + new Vector3(0.2f, 0f, 2.0f));
            Spawn("*bruxa", sSpot + new Vector3(2.8f, 0f, 1.8f));
            Spawn("bruxa", sSpot + new Vector3(-0.9f, 0f, -0.3f));
            FreezeFoes();

            hero.position = sSpot + new Vector3(0f, 0f, -2.8f);
            forward = Vector3.forward;
            hero.rotation = Quaternion.LookRotation(forward);
            CameraFollow(true);
            yield return Film(14);
            Still(folder, "pantano_chefes_gameplay");

            canvas.enabled = false;
            savedCam = view.transform.position;
            view.transform.position = Vector3.Lerp(savedCam, sSpot + Vector3.up * 1.1f, 0.42f);
            Still(folder, "pantano_chefes_close");
            view.transform.position = savedCam;
            canvas.enabled = true;

            // Swamp lineup 2: Common monsters + NPC Sapo de Cartola + Fauna (sapo, lodo, mutuca, sapo_cartola, libelula, peixe_lama)
            foreach (var old in foes) if (old.body) Destroy(old.body.gameObject);
            foes.Clear();
            Spawn("sapo", sSpot + new Vector3(-2.4f, 0f, 1.2f));
            Spawn("lodo", sSpot + new Vector3(-0.7f, 0f, 1.3f));
            Spawn("morcego", sSpot + new Vector3(1.1f, 0f, 1.4f)); // swaps to mutuca in Swamp!
            FreezeFoes();

            Model("hi3d/pet_sapo_cartola", sSpot + new Vector3(2.5f, 0f, 1.0f), world, 1.42f, 180f);
            Model("hi3d/fauna_libelula", sSpot + new Vector3(-1.3f, 1.25f, -0.2f), world, 0.72f, 150f);
            Model("hi3d/fauna_peixe_lama", sSpot + new Vector3(0.9f, 0.35f, -0.3f), world, 0.78f, 140f);

            hero.position = sSpot + new Vector3(0f, 0f, -2.6f);
            CameraFollow(true);
            yield return Film(10);
            Still(folder, "pantano_fauna_gameplay");

            canvas.enabled = false;
            savedCam = view.transform.position;
            view.transform.position = Vector3.Lerp(savedCam, sSpot + Vector3.up * 0.9f, 0.45f);
            Still(folder, "pantano_fauna_close");
            view.transform.position = savedCam;
            canvas.enabled = true;

            view.targetTexture = null;
            Debug.Log("POCKET FIDELITY OK");
            Application.Quit();
        }
    }
}
