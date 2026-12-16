using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CautionAnomaly.EditorTools
{
    public static class VillageTuiles
    {
        public const string Dossier = "Assets/Art/Village/Tuiles/";
        public const string Arbres = "Assets/Art/Village/ArbresTuto/";
        static readonly string[] Noms = { "Toit_Angle_G", "Toit_Faitage", "Toit_Angle_D", "Toit_Plein",
            "Toit_Rive_G", "Toit_Rive_D", "Toit_Egout_G", "Toit_Egout", "Toit_Egout_D",
            "Mur_Enduit", "Mur_Fenetre", "Mur_Colombage", "Porte_Haut", "Porte_Bas", "Mur_Soubassement", "Auvent" };

        public static string Importer()
        {
            AssetDatabase.Refresh();
            var importer = AssetImporter.GetAtPath(Dossier+"KitConstruction.png") as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Kit de construction absent.");
            importer.textureType=TextureImporterType.Sprite; importer.spriteImportMode=SpriteImportMode.Multiple;
            importer.filterMode=FilterMode.Point; importer.mipmapEnabled=false;
            importer.textureCompression=TextureImporterCompression.Uncompressed; importer.maxTextureSize=128;
            importer.spritePixelsPerUnit=32; importer.alphaIsTransparency=true;
            importer.npotScale=TextureImporterNPOTScale.None;
            var settings=new TextureImporterSettings(); importer.ReadTextureSettings(settings);
            settings.spriteMeshType=SpriteMeshType.FullRect; importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            var factory=new SpriteDataProviderFactories(); factory.Init();
            var provider=factory.GetSpriteEditorDataProviderFromObject(importer);
            if(provider==null) throw new InvalidOperationException("Sprite Editor indisponible.");
            provider.InitSpriteEditorDataProvider();
            var capability=provider.GetDataProvider<ISpriteFrameEditCapability>();
            if(capability==null || !capability.GetEditCapability().HasCapability(EEditCapability.CreateAndDeleteSprite))
                throw new InvalidOperationException("Cet importeur interdit la création des sprites.");
            var anciens=provider.GetSpriteRects(); var rects=new List<SpriteRect>();
            // Les rectangles excluent les gouttières transparentes de la planche.
            int[] xs={35,326,638,944}; int[] ys={42,329,626,938};
            int[] ws={270,290,282,270}; int[] hs={269,277,288,278};
            for(int i=0;i<Noms.Length;i++)
            {
                int c=i%4,r=i/4; var old=anciens.FirstOrDefault(s=>s.name==Noms[i]);
                rects.Add(new SpriteRect {name=Noms[i],rect=new Rect(xs[c],1254-ys[r]-hs[r],ws[c],hs[r]),
                    alignment=SpriteAlignment.Center,pivot=new Vector2(.5f,.5f),spriteID=old==null?GUID.Generate():old.spriteID});
            }
            provider.SetSpriteRects(rects.ToArray());
            var ids=provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if(ids==null) throw new InvalidOperationException("Identifiants des sprites indisponibles.");
            ids.SetNameFileIdPairs(rects.Select(s=>new SpriteNameFileIdPair(s.name,s.spriteID)));
            provider.Apply(); importer.SaveAndReimport();
            var sprites=AssetDatabase.LoadAllAssetsAtPath(Dossier+"KitConstruction.png").OfType<Sprite>().ToDictionary(s=>s.name);
            foreach(var nom in Noms)
            {
                var path=Dossier+nom+".asset"; var tile=AssetDatabase.LoadAssetAtPath<Tile>(path);
                if(tile==null) {tile=ScriptableObject.CreateInstance<Tile>(); AssetDatabase.CreateAsset(tile,path);}
                tile.sprite=sprites[nom]; tile.colliderType=Tile.ColliderType.None;
                tile.transform=Matrix4x4.Scale(new Vector3(1/tile.sprite.bounds.size.x,1/tile.sprite.bounds.size.y,1));
                tile.color=Color.white; tile.flags=TileFlags.LockTransform; EditorUtility.SetDirty(tile);
            }
            CopierArbres(); AssetDatabase.SaveAssets();
            return "16 tuiles réutilisables importées ; 3 variantes des arbres du tutoriel enregistrées.";
        }

        static void CopierArbres()
        {
            var scene=EditorSceneManager.OpenPreviewScene("Assets/Scenes/Tuto.unity");
            try
            {
                var foret=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).First(t=>t.name=="Foret_Arbres");
                for(int i=1;i<=3;i++)
                {
                    string source="Assets/Assets Market/Pixel Art Top Down - Basic/Prefab/Plant/PF Props Tree T"+i+".prefab";
                    var sample=foret.Cast<Transform>().First(t=>PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject)==source);
                    var instance=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(source),scene);
                    PrefabUtility.SetPropertyModifications(instance,PrefabUtility.GetPropertyModifications(sample.gameObject));
                    instance.name="Arbre_Tuto_T"+i; instance.transform.SetParent(null);
                    instance.transform.position=Vector3.zero;
                    PrefabUtility.SaveAsPrefabAsset(instance,Arbres+"Arbre_T"+i+".prefab");
                    Object.DestroyImmediate(instance);
                }
            }
            finally {EditorSceneManager.ClosePreviewScene(scene);}
        }

        static Tilemap Carte(Transform parent,string nom,string couche,int ordre)
        {
            var go=new GameObject(nom); SceneManager.MoveGameObjectToScene(go,parent.gameObject.scene);
            go.transform.SetParent(parent,false);
            var map=go.AddComponent<Tilemap>(); map.tileAnchor=new Vector3(.5f,.5f,0);
            var renderer=go.AddComponent<TilemapRenderer>(); renderer.sortingLayerName=couche;
            renderer.sortingOrder=ordre; renderer.mode=TilemapRenderer.Mode.Chunk;
            return map;
        }

        public static void Batir(Transform parent,string nom,Vector2 pied,int largeur,bool boutique)
        {
            var go=new GameObject(nom); SceneManager.MoveGameObjectToScene(go,parent.gameObject.scene);
            go.transform.SetParent(parent,false); go.transform.position=pied;
            // Une grille locale par maison : chaque cellule demeure peignable dans l'éditeur.
            go.AddComponent<Grid>(); var group=go.AddComponent<SortingGroup>(); group.sortingLayerName="Props";
            var facade=Carte(go.transform,"Facade","Props",0);
            var toiture=Carte(go.transform,"Toiture","Props",1);
            var details=Carte(go.transform,"Auvents","Props",2);
            var tiles=Noms.Select(n=>AssetDatabase.LoadAssetAtPath<Tile>(Dossier+n+".asset")).ToArray();
            if(tiles.Any(t=>t==null)) throw new InvalidOperationException("Importer le kit avant de bâtir.");
            int demi=largeur/2;
            // Le centre de la porte est aligné avec le pied et le seuil du bâtiment.
            foreach(var map in new[]{facade,toiture,details}) map.transform.localPosition=new Vector3(-.5f,0,0);
            for(int x=-demi;x<=demi;x++)
            {
                facade.SetTile(new Vector3Int(x,0,0),tiles[x==0?13:14]);
                facade.SetTile(new Vector3Int(x,1,0),tiles[x==0?12:Mathf.Abs(x)==demi?11:Mathf.Abs(x)%2==0?10:9]);
            }
            for(int x=-demi-1;x<=demi+1;x++)
            {
                bool g=x==-demi-1,d=x==demi+1;
                toiture.SetTile(new Vector3Int(x,2,0),tiles[g?6:d?8:7]);
                toiture.SetTile(new Vector3Int(x,3,0),tiles[g?4:d?5:3]);
                toiture.SetTile(new Vector3Int(x,4,0),tiles[g?0:d?2:1]);
            }
            if(boutique) for(int x=1;x<=Mathf.Min(3,demi);x++) details.SetTile(new Vector3Int(x,1,0),tiles[15]);
            var col=go.AddComponent<BoxCollider2D>(); go.layer=LayerMask.NameToLayer("Mur");
            col.offset=new Vector2(0,1.8f); col.size=new Vector2(largeur-.2f,3.1f);
        }

        public static void PoserSol(Transform parent,Vector2 centre,Func<Vector2,float> chemin)
        {
            var fond=Carte(parent,"Prairie_Tuiles","Sol",0);
            var sentiers=Carte(parent,"Chemins_et_bordures","Sol",1);
            const string palette="Assets/Assets Market/Pixel Art Top Down - Basic/Tile Palette/TP Grass/";
            var herbe=Enumerable.Range(0,16).Select(i=>AssetDatabase.LoadAssetAtPath<TileBase>(palette+"TX Tileset Grass "+i+".asset")).ToArray();
            if(herbe.Any(t=>t==null)) throw new InvalidOperationException("Tuiles d'herbe du tutoriel absentes.");
            var plan=new GenerateurForet.Cellule[GenerateurForet.TAILLE,GenerateurForet.TAILLE];
            var rng=new System.Random(84621);
            for(int y=108;y<183;y++) for(int x=11;x<139;x++)
            {
                var p=new Vector2(x+.5f,y+.5f)-centre;
                plan[x,y].nature=chemin(p)<1.45f || new Vector2(p.x/1.1f,p.y).magnitude<5.6f ? GenerateurForet.Nature.Pierre:GenerateurForet.Nature.Herbe;
                fond.SetTile(new Vector3Int(x,y,0),herbe[rng.Next(herbe.Length)]);
            }
            for(int y=109;y<182;y++) for(int x=12;x<138;x++)
                sentiers.SetTile(new Vector3Int(x,y,0),PoseDesBords.ChoisirTuile(x,y,plan,rng));
        }

        public static void PoserArbre(Transform parent,Vector2 pied,int type)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Arbres+"Arbre_T"+type+".prefab");
            if(prefab==null) throw new InvalidOperationException("Arbres du tutoriel non préparés.");
            var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent); go.transform.position=pied;
        }

        /// <summary>Lire le tutoriel dans une scène de prévisualisation sans le modifier.</summary>
        public static string ExaminerArbres()
        {
            var scene=EditorSceneManager.OpenPreviewScene("Assets/Scenes/Tuto.unity");
            try
            {
                var foret=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true))
                    .First(t=>t.name=="Foret_Arbres");
                var exemples=foret.Cast<Transform>().GroupBy(t=>PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject))
                    .Select(g=>g.First()).Take(6).ToArray();
                return string.Join("\n",exemples.Select(t=>t.name+" | "+PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject)
                    +" | échelle="+t.localScale+" | "+string.Join(" ; ",t.GetComponentsInChildren<SpriteRenderer>(true)
                        .Select(r=>r.name+" sprite="+r.sprite.name+" couleur="+r.color+" matériau="+AssetDatabase.GetAssetPath(r.sharedMaterial)+" tri="+r.sortingLayerName))));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
