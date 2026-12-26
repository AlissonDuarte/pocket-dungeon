using System.Collections;
using System.IO;
using System.Linq;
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
            for (int i = 0; i < atlas.books.Length; i++)
            {
                FrameBook(i);
                yield return CaptureFrame(folder, $"{i + 1:00}_{book.theme}_jogo_v10", versionedPair: false);
                var position = view.transform.position;
                var rotation = view.transform.rotation;
                var fog = RenderSettings.fog;
                float far = view.farClipPlane;
                canvas.gameObject.SetActive(false);
                RenderSettings.fog = false;
                view.orthographic = true;
                view.farClipPlane = 1000;
                var min = mapBounds[0];
                var max = mapBounds[1];
                var focus = (min + max) * .5f;
                view.orthographicSize = Mathf.Max((max.x - min.x) * .29f, (max.z - min.z) * .5f) + 14f;
                view.transform.SetPositionAndRotation(focus + new Vector3(0, 420, -25), Quaternion.Euler(86.6f, 0, 0));
                yield return CaptureFrame(folder, $"{i + 1:00}_{book.theme}_mapa_v10", versionedPair: false);
                view.orthographic = false;
                view.farClipPlane = far;
                view.transform.SetPositionAndRotation(position, rotation);
                RenderSettings.fog = fog;
                canvas.gameObject.SetActive(true);

                // 1 captura de missão em andamento por livro (com quest helper e prompt visíveis)
                FrameBookMission(i);
                yield return CaptureFrame(folder, $"{i + 1:00}_{book.theme}_missao_v10", versionedPair: false);
            }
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
            string key = i switch { 1 => "hub", 2 => "fosso", 4 => "enigma", 5 => "hub", 6 => "mini", 7 => "hub", _ => "sala1" };
            int zone=System.Array.FindIndex(book.areas,x=>x.key==key);
            currentArea=Mathf.Max(0,zone);
            visited.Add(currentArea);
            Vector3 center = ZoneCenter(currentArea);
            if (i == 7 && HasMacroTerrain)
            {
                var stair = book.cells.FirstOrDefault(t => !string.IsNullOrEmpty(t.up));
                if (stair != null) { center = board.Center(stair); currentArea = stair.area; }
            }
            hero.position = center;
            if (ambientParticles) ambientParticles.MoveTo(center, 2.8f);
            CameraFollow(true);
            PlayHero("Attack_A");
            UpdateProgress(.04f);
            DrawPlayStatus();
        }

        void FrameBookMission(int i)
        {
            var featured = missions.FirstOrDefault(m => m.rank == MissionRank.Optional && m.props.Any(p => p.live))
                ?? missions.FirstOrDefault(m => m.props.Any(p => p.live));
            if (featured == null) return;
            var prop = featured.props.First(p => p.live);
            Discover(featured);
            Vector3 offset = new Vector3(0, 0, -1.6f);
            Vector3 target = prop.position + offset;
            if (!board.Tiles.ContainsKey(Board.Key(target))) target = prop.position;
            hero.position = target;
            hero.rotation = Quaternion.LookRotation(Flat(prop.position - hero.position + Vector3.forward * 0.01f));
            if (board.Tiles.TryGetValue(Board.Key(hero.position), out var t)) { currentArea = Mathf.Max(0, t.area); visited.Add(currentArea); }
            if (ambientParticles) ambientParticles.MoveTo(hero.position, 2.8f);
            CameraFollow(true);
            UpdateMissions(.04f);
            DrawPlayStatus();
        }

        IEnumerator CaptureFrame(string folder,string name,bool versionedPair = true)
        {
            const int width=1600,height=900;
            var target=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32){antiAliasing=4};
            view.targetTexture=target;
            canvas.renderMode=RenderMode.ScreenSpaceCamera;
            canvas.worldCamera=view;
            canvas.planeDistance=1;
            yield return null;
            Canvas.ForceUpdateCanvases();
            if (!view.orthographic) RefreshSwampReflection(force: true);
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
