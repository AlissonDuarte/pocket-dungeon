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
            // v13: the guide is a resident, not a second traveller. It used to stand one cell from the
            // spawn and, with the hero's own model, read as a clone. Now it waits a few cells away,
            // against the side of the start room, in the book's sepia guide colours.
            int Sides(Tile tile) => Board.Directions.Count(d => !board.Connected(tile.Key, tile.Key + d));
            var entrance = book.cells.Where(tile => tile.area == 0 && tile.c == "." && !tile.bridge &&
                    string.IsNullOrEmpty(tile.up) && Sides(tile) > 0 &&
                    (start.Key - tile.Key).sqrMagnitude is >= 5 and <= 13 &&
                    items.All(item => Distance(item.position, board.Center(tile)) >= 3f))
                .OrderByDescending(tile => tile.z).ThenBy(tile => tile.x).FirstOrDefault()
                ?? book.cells.Where(tile => tile.area == 0 && tile.c == "." && !tile.bridge &&
                    board.Connected(start.Key, tile.Key) && (start.Key - tile.Key).sqrMagnitude == 1)
                .OrderByDescending(tile => tile.z).FirstOrDefault();
            if (entrance == null) return;
            var wallSide = Board.Directions.FirstOrDefault(d => !board.Connected(entrance.Key, entrance.Key + d));
            Vector3 position = board.Center(entrance) + new Vector3(wallSide.x, 0, wallSide.y) * 1.2f;
            position.y = board.Height(position.x, position.z);
            AddItem("guia", position, 0, 0, "models/guardian", Ink("E8A95B"));
            var guide = items[^1].model;
            if (guide) TintRenderers(guide, Ink("C08A5A"));
            PlaceDecal("decal_heroi_anel", position + Vector3.up * .035f, 1.4f, 0,
                new Color(1f,.74f,.35f,.68f), world);
        }
    }
}
