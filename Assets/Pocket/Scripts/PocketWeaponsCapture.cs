using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace PocketDungeon
{
    // --capture-weapons <pasta>: cada arma sozinha e na mão do herói, mais a lista de nomes.
    public sealed partial class PocketGame
    {
        IEnumerator CaptureWeapons(string folder)
        {
            captureMode = true;
            journal = new Journal();
            Directory.CreateDirectory(folder);
            canvas.enabled = false;
            var camera = new GameObject("Câmera das armas").AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Ink("2B2233");
            var studio = new Vector3(0, 300, 0);
            var lamp = new GameObject("Luz do mostruário").AddComponent<Light>();
            lamp.type = LightType.Directional;
            lamp.intensity = 1.3f;
            lamp.transform.rotation = Quaternion.Euler(30f, 200f, 0);
            var fill = Instantiate(lamp);
            fill.intensity = .9f;
            fill.transform.rotation = Quaternion.Euler(20f, -25f, 0);
            var list = new StringBuilder();
            var stage = new GameObject("Palco").transform;
            stage.position = studio;
            var hero = Model("models/guardian", studio + Vector3.right * 30, stage, 1.85f, 0f);
            SetupCharacterAnim(hero, true);
            foreach (var skin in hero.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.updateWhenOffscreen = true;
            PlayChar(hero.transform, "Idle_A");
            HideBakedSword(hero.transform);
            for (int i = 0; i < 30; i++) yield return null;
            var hand = hero.GetComponentsInChildren<Transform>().First(t => t.name == "handslot.r");
            for (int i = 0; i < WeaponLooks.Length; i++)
            {
                var names = atlas.gear[i / 3];
                var holder = new GameObject("Mostruário").transform;
                holder.SetParent(stage, false);
                var weapon = BuildWeapon(i, holder);
                weapon.localRotation = Quaternion.Euler(0, 0, -40f);
                var renderers = holder.GetComponentsInChildren<Renderer>();
                var bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                camera.orthographicSize = Mathf.Max(bounds.extents.x, bounds.extents.y) * 1.15f;
                camera.transform.SetPositionAndRotation(bounds.center + Vector3.back * 8f, Quaternion.identity);
                yield return null;
                Shoot(camera, Path.Combine(folder, $"arma_{i:00}.png"), 360, 360);
                Destroy(holder.gameObject);

                journal.equippedBook[0] = i / 3; journal.equippedTier[0] = i % 3;
                runArm = runShield = "";
                var held = HoldWeapon(hero.transform, null);
                camera.orthographicSize = 1.55f;
                var look = hero.transform.position + Vector3.up * 1f;
                var from = hero.transform.position + hero.transform.rotation * new Vector3(-2.5f, 2.2f, 6f);
                camera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(look - from));
                yield return null;
                held.GetComponent<PocketSupportGrip>()?.Apply();
                if (held.GetComponent<PocketSupportGrip>() is { } grip)
                    Debug.Log($"GRIP {i}: apoio={Vector3.Distance(grip.hand.position, held.position + held.up * .15f):F3}m");
                Shoot(camera, Path.Combine(folder, $"heroi_{i:00}.png"), 360, 360);
                held.gameObject.SetActive(false);
                Destroy(held.gameObject);
                var look2 = WeaponLooks[i];
                bool store = look2.store != null && Resources.Load<GameObject>("PocketStore/" + look2.store);
                list.AppendLine($"{i}\t{i / 3 + 1}\t{i % 3}\t{names.arma[i % 3]}\t{(WeaponLooks[i].twoHands ? "2 mãos · sem escudo" : "1 mão · aceita escudo")}");
            }
            File.WriteAllText(Path.Combine(folder, "armas.tsv"), list.ToString(), new UTF8Encoding(false));
            Debug.Log("POCKET WEAPONS CAPTURE OK " + WeaponLooks.Length);
            Application.Quit(0);
        }

        static void Shoot(Camera camera, string path, int width, int height)
        {
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            camera.targetTexture = target;
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            RenderTexture.active = previous;
            camera.targetTexture = null;
            Destroy(texture);
            target.Release();
            Destroy(target);
        }
    }
}
