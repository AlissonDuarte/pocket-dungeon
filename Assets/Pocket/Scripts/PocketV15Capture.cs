using System.Collections;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    // v15 stills: the free scenery pass in the Crypt and the Swamp (NPCs, cell, coffin, pit, bridges, seals).
    public sealed partial class PocketGame
    {
        IEnumerator V15Film(string folder)
        {
            IEnumerator AtProp(string tag, string name, float back = 3.6f, float side = 0)
            {
                var prop = missionProps.FirstOrDefault(p => p.tag == tag && p.model);
                if (prop == null) { Debug.Log("V15 FILM: no prop " + tag); yield break; }
                yield return BookShot(folder, name, prop.position + Vector3.back * back + Vector3.right * side);
            }

            OpenBook(0); for (int a = 0; a < book.areas.Length; a++) cleared.Add(a); touchMove = Vector2.zero; yield return Film(8);
            yield return AtProp("escudeiro", "cripta_escudeiro_cela");
            yield return AtProp("caixão dourado", "cripta_caixao_dourado");
            var rim = book.cells.Where(t => t.c == "." && !board.Tiles.ContainsKey(t.Key + Vector2Int.down) && board.Tiles.ContainsKey(t.Key + Vector2Int.up))
                .OrderBy(t => Distance(board.Center(t), ZoneCenter(1))).FirstOrDefault();
            if (rim != null) yield return BookShot(folder, "cripta_fosso", board.Center(rim) + Vector3.forward * Board.Cell * .6f);
            var wall = book.cells.Where(t => t.c == "." && !board.Tiles.ContainsKey(t.Key + Vector2Int.up) && board.Tiles.ContainsKey(t.Key + Vector2Int.down))
                .OrderBy(t => Distance(board.Center(t), ZoneCenter(2))).FirstOrDefault();
            if (wall != null) yield return BookShot(folder, "cripta_paredes", board.Center(wall) + Vector3.back * Board.Cell * 1.2f);

            OpenBook(1); for (int a = 0; a < book.areas.Length; a++) cleared.Add(a); touchMove = Vector2.zero; yield return Film(8);
            yield return AtProp("herborista", "pantano_herborista");
            yield return AtProp("Selo de Musgo", "pantano_selo");
            yield return AtProp("pedestal 0", "pantano_pedestal");
            var joint = swampDeckFill.Select(k => board.Tiles.TryGetValue(k, out var t) ? t : null).Where(t => t != null)
                .OrderBy(t => Distance(board.Center(t), ZoneCenter(0))).FirstOrDefault();
            if (joint != null) yield return BookShot(folder, "pantano_ponte_juncao", board.Center(joint) + Vector3.back * 1.5f);
            var span = book.cells.Where(t => t.bridge).OrderBy(t => Distance(board.Center(t), ZoneCenter(1))).FirstOrDefault();
            if (span != null) yield return BookShot(folder, "pantano_ponte", board.Center(span));

            view.targetTexture = null;
            Debug.Log("POCKET FIDELITY OK");
            Application.Quit();
        }
    }
}
