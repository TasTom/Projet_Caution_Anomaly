using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Auto-tuile "blob" 47 pièces (8 voisins : 4 cardinaux + 4 coins intérieurs) en 128x128
/// (PPU 128) pour les chemins de terre et la place pavée du village.
///
/// Pourquoi 47 pièces au lieu de 16 : le masque cardinal seul produit des coins intérieurs
/// carrés (escalier visible sur les chemins en diagonale). L'auto-tuile blob arrondit aussi
/// les coins intérieurs et utilise les 4 quarts seamless pour les cellules pleines (masque 255).
/// </summary>
[CreateAssetMenu(menuName = "Caution Anomaly/Tuile Auto Village 47")]
public class TuileAutoVillage : TileBase
{
    /// <summary>
    /// Table directe de 256 entrées indexée par masque canonique 8 bits :
    /// N=1, E=2, S=4, O=8, NE=16 (si N&E), SE=32 (si S&E), SO=64 (si S&O), NO=128 (si N&O).
    /// </summary>
    public Sprite[] variantesBlob256;

    /// <summary>4 quarts seamless 128x128 utilisés quand les 8 voisins sont présents (masque 255).</summary>
    public Sprite[] quartsCentre;

    public override void RefreshTile(Vector3Int position, ITilemap tilemap)
    {
        for (int dy = -1; dy <= 1; dy++)
        for (int dx = -1; dx <= 1; dx++)
            tilemap.RefreshTile(position + new Vector3Int(dx, dy, 0));
    }

    public override void GetTileData(Vector3Int position, ITilemap tilemap, ref TileData tileData)
    {
        if (variantesBlob256 == null || variantesBlob256.Length < 256) return;

        bool n = EstMeme(tilemap, position + Vector3Int.up);
        bool e = EstMeme(tilemap, position + Vector3Int.right);
        bool s = EstMeme(tilemap, position + Vector3Int.down);
        bool o = EstMeme(tilemap, position + Vector3Int.left);

        int masque = (n ? 1 : 0) | (e ? 2 : 0) | (s ? 4 : 0) | (o ? 8 : 0);
        if (n && e && EstMeme(tilemap, position + new Vector3Int(1, 1, 0))) masque |= 16;
        if (s && e && EstMeme(tilemap, position + new Vector3Int(1, -1, 0))) masque |= 32;
        if (s && o && EstMeme(tilemap, position + new Vector3Int(-1, -1, 0))) masque |= 64;
        if (n && o && EstMeme(tilemap, position + new Vector3Int(-1, 1, 0))) masque |= 128;

        if (masque == 255 && quartsCentre != null && quartsCentre.Length >= 4)
        {
            int tx = position.x & 1;
            int ty = 1 - (position.y & 1);
            tileData.sprite = quartsCentre[ty * 2 + tx];
        }
        else
        {
            tileData.sprite = variantesBlob256[masque];
        }

        tileData.color = Color.white;
        tileData.transform = Matrix4x4.identity;
        tileData.colliderType = Tile.ColliderType.None;
        tileData.flags = TileFlags.LockTransform;
    }

    bool EstMeme(ITilemap tilemap, Vector3Int pos)
    {
        return tilemap.GetTile(pos) == this;
    }
}
