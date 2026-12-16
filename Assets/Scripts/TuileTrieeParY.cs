using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Une tuile de mur qui se trie par SA POSITION, et non par l'ordre du Tilemap.
///
/// LE PROBLEME, et il est geometrique.
///
/// Un mur de 2,5D fait 3 cellules de haut : sa cellule de sol en y, et son sprite qui couvre
/// l'ecran de y a y+3. Deux murs qui se suivent vers le nord se recouvrent donc sur deux
/// cellules — celui de y+1 monte de y+1 a y+4, celui de y de y a y+3.
///
/// Dans une vue de dessus, c'est le mur du SUD qui passe DEVANT : il est plus pres de la
/// camera. C'est l'ordre du peintre — on dessine ce qui est loin, puis ce qui est proche
/// par-dessus.
///
/// Or un Tilemap ordinaire ne le garantit pas. Il dessine ses tuiles groupees par PAQUETS
/// (`Chunk`), dans l'ordre de leur position dans le paquet, et rien n'oblige un paquet a
/// etre trie par Y. Deux murs qui se chevauchent peuvent donc sortir dans n'importe quel
/// ordre, et le mur du nord recouvrir celui du sud — un mur qui passe derriere un autre
/// qu'il devrait masquer.
///
/// LA SOLUTION EST DANS LA TUILE, pas dans le Tilemap.
///
/// `TileData.sortingOrder` est lu POUR CHAQUE CELLULE au moment du rendu. Une tuile peut
/// donc se donner un ordre calcule depuis sa position, et rendre le tri explicite au lieu
/// de dependre d'une heuristique :
///
///     sortingOrder = -y        plus la cellule est BASSE, plus elle passe devant
///
///     mur en y=3   ->  ordre -3     dessine en DERNIER, donc devant
///     mur en y=5   ->  ordre -5     dessine avant
///
/// Le signe negatif est le point important : dans une vue de dessus, un Y plus PETIT est
/// plus PROCHE de la camera. Un ordre croissant avec Y dessinerait le nord par-dessus le
/// sud — exactement l'inverse.
///
/// CE QUE CETTE TUILE NE REGLE PAS, et il faut le savoir : un mur cache le sol sur deux
/// cellules au nord de sa base. Ce n'est pas un defaut de tri, c'est la hauteur du mur —
/// un mur de trois cellules empeche de voir ce qu'il y a derriere lui, exactement comme
/// dans un jeu en perspective. Le seul remede est de reduire le mur.
/// </summary>
public class TuileTrieeParY : Tile
{
    /// <summary>
    /// L'ordre de tri, applique par la PROFONDEUR.
    ///
    /// `TileData` n'a pas de champ d'ordre de tri — verifie en listant ses membres reels,
    /// apres avoir ecrit un `tileData.sortingOrder` qui ne compilait pas. Ce qui existe,
    /// c'est `transform` : une matrice appliquee a la tuile au moment du rendu. On s'en
    /// sert pour decaler chaque cellule d'une fraction de Z, ce qui suffit au tri.
    ///
    /// POURQUOI UN Z DECROISSANT AVEC Y.
    ///
    /// Une camera 2D regarde vers -Z : un objet de Z PLUS GRAND est PLUS LOIN. Le rendu des
    /// sprites transparents se fait de l'arriere vers l'avant, donc les grands Z d'abord.
    ///
    ///     z = +y * 0,001       un mur du nord a un Z plus grand, donc dessine AVANT
    ///                          un mur du sud passe donc DEVANT lui
    ///
    /// Le facteur est minuscule a dessein : il doit departager des cellules voisines sans
    /// jamais deplacer quoi que ce soit a l'ecran. Un millimetre par cellule suffit, et
    /// personne ne le verra jamais.
    /// </summary>
    public override void GetTileData(Vector3Int position, ITilemap tilemap, ref TileData tileData)
    {
        base.GetTileData(position, tilemap, ref tileData);
        tileData.transform = Matrix4x4.Translate(new Vector3(0f, 0f, position.y * 0.001f));
    }
}
