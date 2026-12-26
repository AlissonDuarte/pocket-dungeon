using System.Collections;
using System.IO;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        IEnumerator CaptureSet(string folder)
        {
            captureMode=true;
            Directory.CreateDirectory(folder);
            journal = new Journal();
            OpenHub();
            yield return CaptureFrame(folder, "00_biblioteca_v6", versionedPair: false);
            for (int i = 0; i < atlas.books.Length; i++)
            {
                FrameBook(i);
                Vector3 focus = hero.position + Vector3.up * .85f;
                view.transform.position = focus + (view.transform.position - focus) * 1.24f;
                yield return CaptureFrame(folder, $"{i + 1:00}_{book.theme}_v6", versionedPair: false);
            }
            OpenHub();
            DrawBuild();
            yield return CaptureFrame(folder, "09_build_v6", versionedPair: false);
            var outfit = System.Array.Find(Outfits, entry => entry != null && entry.source == OutfitSource.Drop);
            if (outfit != null)
            {
                journal.ownedOutfits = new[] { outfit.id };
                EquipOutfit(outfit.id, new MockPocketStore(false));
            }
            journal.gold = 120;
            journal.earnedCrystals = 16;
            DrawWardrobe();
            yield return CaptureFrame(folder, "10_guarda_roupa_v6", versionedPair: false);
            FrameBook(1);
            SpawnLoot(LootKind.Coins, hero.position + new Vector3(-1.9f, 0, 1.9f), 8);
            SpawnLoot(LootKind.Crystals, hero.position + new Vector3(2.1f, 0, 1.2f), 2);
            if (outfit != null)
                SpawnLoot(LootKind.Outfit, hero.position + new Vector3(1.5f, 0, -2f), 1, outfit.id);
            yield return CaptureFrame(folder, "11_hud_loot_v6", versionedPair: false);
            Debug.Log("POCKET CAPTURES OK");
            Application.Quit();
        }

        IEnumerator CaptureSwamp(string folder)
        {
            captureMode = true;
            Directory.CreateDirectory(folder);
            FrameBook(1);
            yield return CaptureFrame(folder, "02_pantano_v5", versionedPair: false);
            Application.Quit();
        }

        void FrameBook(int i)
        {
            OpenBook(i);
            int zone=System.Array.FindIndex(book.areas,x=>x.key==(i is 1 or 7?"hub":"sala1"));
            currentArea=Mathf.Max(0,zone);
            visited.Add(currentArea);
            Vector3 center = ZoneCenter(currentArea);
            hero.position = center;
            if (ambientParticles) ambientParticles.MoveTo(center, 2.8f);
            CameraFollow(true);
            PlayHero("Attack_A");
            UpdateProgress(.04f);
            DrawPlayStatus();
        }

        IEnumerator CaptureFrame(string folder,string name,bool versionedPair = true)
        {
            const int width=1600,height=900;
            var target=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);
            view.targetTexture=target;
            canvas.renderMode=RenderMode.ScreenSpaceCamera;
            canvas.worldCamera=view;
            canvas.planeDistance=1;
            yield return null;
            Canvas.ForceUpdateCanvases();
            RefreshSwampReflection(force: true);
            view.Render();
            var previous=RenderTexture.active;
            RenderTexture.active=target;
            var texture=new Texture2D(width,height,TextureFormat.RGB24,false);
            texture.ReadPixels(new Rect(0,0,width,height),0,0);
            texture.Apply();
            byte[] png = texture.EncodeToPNG();
            File.WriteAllBytes(Path.Combine(folder,name+".png"), png);
            if(versionedPair) File.WriteAllBytes(Path.Combine(folder,name+"_v3.png"), png);
            RenderTexture.active=previous;
            view.targetTexture=null;
            Destroy(target);
            Destroy(texture);
            Debug.Log("POCKET SHOT "+name);
        }
    }
}
