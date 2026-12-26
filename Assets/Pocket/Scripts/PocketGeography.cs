using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        float sinkTime;
        static readonly string[] GeographyAdvice = {
            "",
            "Guia: procure as passarelas. O lodo e raso, mas prende os passos.",
            "Mineiro: siga os trilhos. O carrinho liga as duas pontas da galeria.",
            "Guardia: quanto mais tempo na areia movediça, mais ela prende. Use a esquiva para sair.",
            "Vigia: no lago, comece a virar cedo. A neve segura seus passos.",
            "Batedora: siga as trilhas entre as raizes. As arvores escondem o que vem depois.",
            "Ferreiro: atravesse pela ponte. As duas faixas quentes alternam a cada poucos segundos.",
            "Cartografa: as escadas acompanham a espiral. Procure as passagens entre as estantes."
        };

        void AddGeographyGuide()
        {
            if (selectedBook == 0) return;
            var start = book.cells.First(tile => tile.area == 0 && tile.c == "P");
            var entrance = book.cells.Where(tile => tile.area == 0 && tile.c == "." && !tile.bridge &&
                    board.Connected(start.Key, tile.Key) && (start.Key - tile.Key).sqrMagnitude == 1 &&
                    items.All(item => Distance(item.position, board.Center(tile)) >= 3f))
                .OrderByDescending(tile => tile.z).FirstOrDefault();
            if (entrance == null) return;
            Vector3 position = Vector3.Lerp(board.Center(start), board.Center(entrance), .63f);
            AddItem("guia", position, 0, 0, "models/guardian", Ink("E8A95B"));
            PlaceDecal("decal_heroi_anel", position + Vector3.up * .035f, 1.4f, 0,
                new Color(1f,.74f,.35f,.68f), world);
        }
    }
}
