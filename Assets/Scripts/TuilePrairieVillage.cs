using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Tuile de sol raccordable sur une planche 2x2 de tuiles 128x128 (PPU 128).
///
/// Pourquoi une TileBase dédiée au lieu de 4 tuiles tirées au hasard :
/// un tirage aléatoire casse la continuité entre les 4 quarts d'une planche 256x256
/// et crée un damier visible. L'indexation par parité (x, y) aligne exactement les
/// quatre quarts sans couture tout en supprimant la répétition à pas de 1 cellule.
/// </summary>
[CreateAssetMenu(menuName = "Caution Anomaly/Tuile Prairie 2x2")]
public class TuilePrairieVillage : TileBase
{
    /// <summary>Quatre quarts 128x128 dans l'ordre image : [0]=HG, [1]=HD, [2]=BG, [3]=BD.</summary>
    public Sprite[] quarts;

    public override void GetTileData(Vector3Int position, ITilemap tilemap, ref TileData tileData)
    {
        if (quarts == null || quarts.Length == 0) return;
        int tx = position.x & 1;
        // L'axe Y image descend alors que l'axe Y Unity monte : on inverse la parité Y.
        int ty = 1 - (position.y & 1);
        int index = (quarts.Length >= 4) ? (ty * 2 + tx) : 0;
        tileData.sprite = quarts[index];
        tileData.color = Color.white;
        tileData.transform = Matrix4x4.identity;
        tileData.colliderType = Tile.ColliderType.None;
        tileData.flags = TileFlags.LockTransform;
    }
}
