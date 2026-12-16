using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Composition ouverte : petits quartiers, chemins et bâtiments habillés.
    /// Les illustrations sont découpées en modules éditables ; aucune muraille
    /// ni collision périphérique ne limite artificiellement le village.
    /// </summary>
    public static class VillageOuvert
    {
        const string ART = "Assets/Art/Village/";
        const string RACINE = "Village_Construction";
        static readonly Vector2 Centre = new Vector2(75,144);
        struct Maison
        {
            public string nom, art; public Vector2 pied; public float largeur;
            public Maison(string n,string a,float x,float y,float l)
            { nom=n; art=a; pied=new Vector2(x,y); largeur=l; }
        }
        static readonly Maison[] Maisons = {
            new Maison("Echoppe_des_voyageurs","echoppe",-10,7,10),
            new Maison("Atelier_des_herbes","atelier",10,9,9),
            new Maison("Maison_du_verger","maison",-23,0,7),
            new Maison("Maison_des_fleurs","maison",22,-1,7),
            new Maison("Maison_du_sud","maison",-13,-11,7),
            new Maison("Maison_du_sentier","maison",13,-12,7),
            new Maison("Maison_haute","maison",-4,20,7),
            new Maison("Atelier_du_nord","atelier",19,20,8),
            new Maison("Maison_des_erables","maison",-23,17,7)
        };
        static readonly Vector2[] Axe = { new Vector2(0,-32),new Vector2(-1,-20),new Vector2(1,-12),new Vector2(0,0),new Vector2(2,11),new Vector2(0,27),new Vector2(3,34) };
        static readonly List<Vector2> Arbres = new List<Vector2>();

        static GameObject Creer(string nom,Transform parent)
        {
            var go=new GameObject(nom); SceneManager.MoveGameObjectToScene(go,parent.gameObject.scene);
            go.transform.SetParent(parent,false); return go;
        }

        /// <summary>Import Unity natif ; les sous-sprites existants gardent leur GUID.</summary>
        public static string Importer()
        {
            AssetDatabase.Refresh();
            foreach(string nom in new[] {"echoppe","maison","atelier","erable"})
            {
                string chemin=ART+"Textures/"+nom+".png";
                var importer=AssetImporter.GetAtPath(chemin) as TextureImporter;
                if(importer==null) throw new InvalidOperationException("Image absente : "+chemin);
                importer.textureType=TextureImporterType.Sprite;
                importer.spriteImportMode=nom=="erable"?SpriteImportMode.Single:SpriteImportMode.Multiple;
                importer.filterMode=FilterMode.Point; importer.mipmapEnabled=false;
                importer.textureCompression=TextureImporterCompression.Uncompressed;
                importer.maxTextureSize=nom=="erable"?128:256;
                importer.alphaIsTransparency=true; importer.npotScale=TextureImporterNPOTScale.None;
                importer.spritePixelsPerUnit=32; importer.SaveAndReimport();
                var factory=new SpriteDataProviderFactories(); factory.Init();
                var provider=factory.GetSpriteEditorDataProviderFromObject(importer);
                if(provider==null) throw new InvalidOperationException("Importeur sans Sprite Editor.");
                provider.InitSpriteEditorDataProvider();
                var cap=provider.GetDataProvider<ISpriteFrameEditCapability>();
                if(cap==null) throw new InvalidOperationException("Capacités de découpe indisponibles.");
                var droits=cap.GetEditCapability();
                if(!droits.HasCapability(nom=="erable"?EEditCapability.EditPivot:EEditCapability.CreateAndDeleteSprite))
                    throw new InvalidOperationException("Découpe ou pivot non autorisé par l'importeur.");
                var anciens=provider.GetSpriteRects();
                if(nom=="erable")
                {
                    foreach(var s in anciens) { s.alignment=SpriteAlignment.Custom; s.pivot=new Vector2(0.5f,0.08f); }
                    provider.SetSpriteRects(anciens);
                }
                else
                {
                    importer.GetSourceTextureWidthAndHeight(out int w,out int h);
                    float pas=w/8f;
                    var rects=new List<SpriteRect>();
                    for(int y=0;y<Mathf.CeilToInt(h/pas);y++)
                        for(int x=0;x<8;x++)
                        {
                            string id=nom+"_"+x+"_"+y;
                            var ancien=anciens.FirstOrDefault(s=>s.name==id);
                            rects.Add(new SpriteRect { name=id,
                                rect=new Rect(x*pas,y*pas,pas,Mathf.Min(pas,h-y*pas)),
                                alignment=SpriteAlignment.BottomLeft,pivot=Vector2.zero,
                                spriteID=ancien!=null?ancien.spriteID:GUID.Generate() });
                        }
                    provider.SetSpriteRects(rects.ToArray());
                    var ids=provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
                    if(ids==null) throw new InvalidOperationException("Correspondance des sous-sprites indisponible.");
                    ids.SetNameFileIdPairs(rects.Select(s=>new SpriteNameFileIdPair(s.name,s.spriteID)));
                }
                provider.Apply(); importer.SaveAndReimport();
            }
            return "3 bâtiments découpés en modules et 1 érable importés en Point, sans compression ni mipmaps.";
        }

        static Material Materiau(string nom,Color couleur,Color ombre,int type)
        {
            string chemin=ART+nom+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(chemin);
            if(mat==null) { mat=new Material(Shader.Find("CautionAnomaly/VillageSol")); AssetDatabase.CreateAsset(mat,chemin); }
            else Undo.RecordObject(mat,"Palette du village");
            mat.SetColor("_Base",couleur); mat.SetColor("_Shade",ombre); mat.SetFloat("_Kind",type);
            EditorUtility.SetDirty(mat); return mat;
        }

        static float Segment(Vector2 p,Vector2 a,Vector2 b)
        { var d=b-a; return Vector2.Distance(p,a+d*Mathf.Clamp01(Vector2.Dot(p-a,d)/d.sqrMagnitude)); }
        static float Chemin(Vector2 p)
        {
            float d=100;
            for(int i=1;i<Axe.Length;i++) d=Mathf.Min(d,Segment(p,Axe[i-1],Axe[i]));
            foreach(var m in Maisons)
            {
                var sortie=m.pied+Vector2.down;
                var coude=new Vector2(m.pied.x*0.45f,m.pied.y-3);
                var jonction=new Vector2(0,m.pied.y-3);
                d=Mathf.Min(d,Segment(p,sortie,coude),Segment(p,coude,jonction));
            }
            return d;
        }
        static bool Emprise(Vector2 p,float marge)
        { return Maisons.Any(m=>p.x>m.pied.x-m.largeur*0.43f-marge && p.x<m.pied.x+m.largeur*0.43f+marge
            && p.y>m.pied.y+0.25f-marge && p.y<m.pied.y+3.5f+marge); }

        static void MeshSol(Transform parent,string nom,Material mat,Func<Vector2,bool> accepte,int ordre,float pas)
        {
            var sommets=new List<Vector3>(); var triangles=new List<int>(); var couleurs=new List<Color>();
            // Fusionner les cellules contiguës en bandes conserve le contour pixel
            // par pixel sans multiplier inutilement les triangles au milieu du chemin.
            void Bande(float x,float y,float largeur)
            {
                int n=sommets.Count;
                sommets.Add(new Vector3(x,y)); sommets.Add(new Vector3(x+largeur,y));
                sommets.Add(new Vector3(x+largeur,y+pas)); sommets.Add(new Vector3(x,y+pas));
                for(int k=0;k<4;k++) couleurs.Add(Color.white);
                triangles.AddRange(new[]{n,n+2,n+1,n,n+3,n+2});
            }
            for(float y=-36;y<39;y+=pas)
            {
                float debut=float.NaN;
                for(float x=-64;x<=64;x+=pas)
                {
                    bool rempli=x<64 && accepte(new Vector2(x+pas*0.5f,y+pas*0.5f));
                    if(rempli && float.IsNaN(debut)) debut=x;
                    if(!rempli && !float.IsNaN(debut)) { Bande(debut,y,x-debut); debut=float.NaN; }
                }
            }
            var mesh=new Mesh {name=nom,indexFormat=IndexFormat.UInt32};
            mesh.SetVertices(sommets); mesh.SetTriangles(triangles,0); mesh.SetColors(couleurs); mesh.RecalculateBounds();
            string path=ART+nom+".asset"; var existant=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(existant==null) AssetDatabase.CreateAsset(mesh,path);
            else
            {
                Undo.RegisterCompleteObjectUndo(existant,"Terrain du village");
                existant.Clear(); existant.indexFormat=IndexFormat.UInt32;
                existant.SetVertices(sommets); existant.SetTriangles(triangles,0); existant.SetColors(couleurs);
                existant.RecalculateBounds(); EditorUtility.SetDirty(existant);
                Object.DestroyImmediate(mesh); mesh=existant;
            }
            var go=Creer(nom,parent); go.transform.position=Centre;
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var sr=go.AddComponent<MeshRenderer>(); sr.sharedMaterial=mat; sr.sortingLayerName="Sol"; sr.sortingOrder=ordre;
        }

        static void Batiment(Transform parent,Maison m)
        {
            var sprites=AssetDatabase.LoadAllAssetsAtPath(ART+"Textures/"+m.art+".png").OfType<Sprite>().ToArray();
            if(sprites.Length<40) throw new InvalidOperationException("Bâtiment non découpé : "+m.art);
            var go=Creer(m.nom,parent); go.transform.position=Centre+m.pied;
            var groupe=go.AddComponent<SortingGroup>(); groupe.sortingLayerName="Props";
            float unite=m.largeur/8f;
            foreach(var sprite in sprites)
            {
                var morceaux=sprite.name.Split('_'); int x=int.Parse(morceaux[1]),y=int.Parse(morceaux[2]);
                var piece=Creer("Module_"+x+"_"+y,go.transform);
                piece.transform.localPosition=new Vector3((x-4)*unite,y*unite-0.62f,0);
                float facteur=unite/sprite.bounds.size.x;
                piece.transform.localScale=Vector3.one*facteur;
                var sr=piece.AddComponent<SpriteRenderer>(); sr.sprite=sprite; sr.sortingLayerName="Props";
            }
            var col=go.AddComponent<BoxCollider2D>(); go.layer=LayerMask.NameToLayer("Mur");
            col.offset=new Vector2(0,1.9f); col.size=new Vector2(m.largeur*0.79f,3.1f);
        }

        static GameObject Illustration(Transform parent,string nom,Sprite sprite,Vector2 position,float largeur)
        {
            var go=Creer(nom,parent); go.transform.position=Centre+position;
            var sr=go.AddComponent<SpriteRenderer>(); sr.sprite=sprite; sr.sortingLayerName="Props";
            sr.spriteSortPoint=SpriteSortPoint.Pivot;
            go.transform.localScale=Vector3.one*(largeur/sprite.bounds.size.x);
            return go;
        }

        static void Decor(Transform parent)
        {
            const string prefabs="Assets/Assets Market/Pixel Art Top Down - Basic/Prefab";
            var catalogue=AssetDatabase.FindAssets("t:Prefab",new[]{prefabs}).Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>).Where(g=>g!=null).GroupBy(g=>g.name).ToDictionary(g=>g.Key,g=>g.First());
            void Poser(string nom,float x,float y,float taille=1)
            {
                if(!catalogue.TryGetValue(nom,out var prefab)) throw new InvalidOperationException("Décor absent : "+nom);
                var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);
                go.transform.position=Centre+new Vector2(x,y); go.transform.localScale=Vector3.one*taille;
                var group=go.AddComponent<SortingGroup>(); group.sortingLayerName="Props";
                foreach(var sr in go.GetComponentsInChildren<SpriteRenderer>())
                {
                    sr.sortingLayerName="Props";
                    if(sr.name.IndexOf("Shadow",StringComparison.OrdinalIgnoreCase)>=0) sr.sortingOrder=-1;
                    else sr.sortingOrder=0;
                }
            }
            // Le puits sert de repère. Le passage central reste large et libre.
            Poser("PF Props Well",-3,0,1.35f);
            Poser("PF Props Stone Bench S",-6,-3,1.2f); Poser("PF Props Stone Bench S",4,-3,1.2f);
            Poser("PF Props Stone Lantern",-7,3); Poser("PF Props Stone Lantern",5,3);
            foreach(var m in Maisons)
            {
                Poser("PF Props Barrel",m.pied.x-m.largeur*0.39f,m.pied.y-0.3f);
                Poser("PF Props Crate",m.pied.x-m.largeur*0.38f-0.8f,m.pied.y+0.2f);
                Poser("PF Props Pot A",m.pied.x+m.largeur*0.39f,m.pied.y-0.25f);
                Poser("PF Flower",m.pied.x+m.largeur*0.39f,m.pied.y-0.05f,0.8f);
            }
            var erable=AssetDatabase.LoadAssetAtPath<Sprite>(ART+"Textures/erable.png");
            if(erable==null) throw new InvalidOperationException("Érable absent.");
            var points=new List<Vector2>();
            Vector2[] places={new Vector2(-7,-6),new Vector2(8,-5),new Vector2(-18,9),new Vector2(18,8),new Vector2(-11,19),new Vector2(6,21)};
            var rng=new System.Random(20482);
            foreach(var p in places) points.Add(p);
            for(int i=0;i<1200 && points.Count<68;i++)
            {
                var p=new Vector2(rng.Next(-38,39),rng.Next(-26,33));
                if(Chemin(p)<5 || Emprise(p,4) || p.magnitude<12 || points.Any(a=>(a-p).sqrMagnitude<28)) continue;
                points.Add(p);
            }
            foreach(var p in points)
            {
                float largeur=4.2f+(float)rng.NextDouble()*1.2f;
                var arbre=Illustration(parent,"Erable",erable,p,largeur);
                var sr=arbre.GetComponent<SpriteRenderer>();
                sr.color=Color.Lerp(Color.white,new Color(0.92f,0.83f,0.68f), (float)rng.NextDouble()*0.5f);
                sr.flipX=rng.Next(2)==0;
                arbre.layer=LayerMask.NameToLayer("Props_Solide");
                var col=arbre.AddComponent<CircleCollider2D>(); col.radius=0.35f/arbre.transform.localScale.x;
                Poser("PF Props Bush T2",p.x-1.2f,p.y-0.3f,1.1f);
            }
            Arbres.Clear(); Arbres.AddRange(points);
            for(int i=0;i<130;i++)
            {
                var p=new Vector2(rng.Next(-30,31),rng.Next(-24,30));
                if(Chemin(p)<3 || Emprise(p,1.5f)) continue;
                Poser(i%3==0?"PF Flower":"PF Grass C",p.x,p.y,0.8f+(float)rng.NextDouble()*0.5f);
            }
            // Petits groupes de mobilier existant pour donner une fonction aux abords.
            foreach(var item in new[]{ ("charrette",new Vector2(-17,5),2.4f), ("buche",new Vector2(15,10),1.7f),
                ("sacs",new Vector2(-15,8),1.5f), ("enclume",new Vector2(16,20),1.3f) })
            {
                var sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Characters/Props/"+item.Item1+".png");
                if(sprite!=null) Illustration(parent,item.Item1,sprite,item.Item2,item.Item3);
            }
            // Habitants de décor : aucun dialogue ou service fictif n'est branché.
            foreach(var habitant in new[]{ ("femme",new Vector2(-6,5)), ("mineur",new Vector2(7,7)),
                ("vieille",new Vector2(-1,-3)), ("enfant",new Vector2(5,-8)), ("chien",new Vector2(6,-9)) })
            {
                var sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Characters/NPC/Sprites/"+habitant.Item1+".png");
                if(sprite!=null) Illustration(parent,"Habitant_"+habitant.Item1,sprite,habitant.Item2+Vector2.up*0.65f,1.5f);
            }
        }

        static bool Ombre(Vector2 p)
        {
            foreach(var m in Maisons)
            {
                var d=p-m.pied-new Vector2(0.5f,0.6f);
                if(d.x*d.x/(m.largeur*m.largeur*0.21f)+d.y*d.y/1.3f<1) return true;
            }
            foreach(var a in Arbres)
            {
                var d=p-a-new Vector2(0.6f,0.1f);
                if(d.x*d.x/4f+d.y*d.y/0.55f<1) return true;
            }
            return false;
        }

        public static string Construire()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!="Assets/Scenes/Village.unity" || EditorApplication.isPlaying)
                throw new InvalidOperationException("Ouvrir Village hors mode Play.");
            if(Shader.Find("CautionAnomaly/VillageSol")==null) throw new InvalidOperationException("Shader du sol absent.");
            foreach(var nom in new[]{"echoppe","maison","atelier"})
                if(AssetDatabase.LoadAllAssetsAtPath(ART+"Textures/"+nom+".png").OfType<Sprite>().Count()<40)
                    throw new InvalidOperationException("Exécuter VillageOuvert.Importer avant de construire.");
            var grid=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Grid>(true)).First();
            var cameras=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Camera>(true)).ToArray();
            if(cameras.Length!=1) throw new InvalidOperationException("Une caméra unique est requise.");
            Undo.IncrementCurrentGroup(); int groupe=Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Village ouvert");
            GameObject racine=null;
            try
            {
                foreach(var t in grid.transform.Cast<Transform>().ToArray())
                    if(t.name==RACINE || t.name=="Village_Cloture") Undo.DestroyObjectImmediate(t.gameObject);
                racine=Creer(RACINE,grid.transform);
                var terrain=Creer("Terrain",racine.transform).transform;
                var maisons=Creer("Maisons_modulaires",racine.transform).transform;
                var decor=Creer("Jardins_et_mobilier",racine.transform).transform;
                var herbe=Materiau("Herbe",new Color(0.42f,0.50f,0.29f),new Color(0.34f,0.43f,0.25f),0);
                var terre=Materiau("Terre",new Color(0.69f,0.59f,0.40f),new Color(0.64f,0.54f,0.36f),1);
                var pave=Materiau("Place",new Color(0.64f,0.60f,0.47f),new Color(0.60f,0.56f,0.44f),2);
                MeshSol(terrain,"Prairie",herbe,p=>true,0,2);
                MeshSol(terrain,"Sentiers",terre,p=> {
                    float bruit=(Mathf.PerlinNoise(p.x*1.1f+100,p.y*1.1f+100)-0.5f)*0.6f;
                    return Chemin(p)<1.35f+bruit
                        || new Vector2(p.x/1.1f,p.y).magnitude<6.6f+bruit;
                },1,0.125f);
                MeshSol(terrain,"Place_du_puits",pave,p=>new Vector2(p.x/1.1f,p.y).magnitude<5.6f+(Mathf.PerlinNoise(p.x,p.y)-0.5f)*0.3f,2,0.125f);
                foreach(var m in Maisons) Batiment(maisons,m);
                Decor(decor);
                string cheminOmbre=ART+"Ombres.mat";
                var ombre=AssetDatabase.LoadAssetAtPath<Material>(cheminOmbre);
                if(ombre==null) { ombre=new Material(Shader.Find("Sprites/Default")); AssetDatabase.CreateAsset(ombre,cheminOmbre); }
                ombre.color=new Color(0.19f,0.13f,0.23f,0.25f);
                MeshSol(terrain,"Ombres_de_contact",ombre,Ombre,3,0.125f);
                Undo.RegisterCreatedObjectUndo(racine,"Village ouvert");
                var camera=cameras[0]; Undo.RecordObjects(new Object[]{camera,camera.transform},"Cadrer le village");
                camera.orthographic=true; camera.orthographicSize=12;
                camera.transform.position=new Vector3(75,149,-10); camera.allowMSAA=false; camera.allowHDR=false;
                camera.transparencySortMode=TransparencySortMode.CustomAxis;
                camera.transparencySortAxis=Vector3.up;
                EditorSceneManager.MarkSceneDirty(scene); AssetDatabase.SaveAssets();
                Undo.FlushUndoRecordObjects(); Undo.CollapseUndoOperations(groupe);
                return Verifier();
            }
            catch { Undo.RevertAllDownToGroup(groupe); if(racine!=null) Object.DestroyImmediate(racine); throw; }
        }

        public static string Verifier()
        {
            var scene=SceneManager.GetActiveScene();
            var tous=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();
            var erreurs=new List<string>(); Physics2D.SyncTransforms();
            if(tous.Any(t=>t.name=="Village_Cloture" || t.name=="Enceinte")) erreurs.Add("Ancienne enceinte encore présente");
            if(tous.Count(t=>t.name==RACINE)!=1) erreurs.Add("Racine générée absente ou dupliquée");
            int manquants=tous.Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
            if(manquants>0) erreurs.Add("Scripts manquants : "+manquants);
            var masques=LayerMask.GetMask("Mur","Props_Solide","Props");
            bool Libre(Vector2 p)=>!Physics2D.OverlapCircleAll(Centre+p,0.28f,masques).Any(c=>!c.isTrigger);
            var vus=new HashSet<Vector2Int>(); var file=new Queue<Vector2Int>();
            var debut=new Vector2Int(0,-30); vus.Add(debut); file.Enqueue(debut);
            var voisins=new[]{Vector2Int.left,Vector2Int.right,Vector2Int.up,Vector2Int.down};
            while(file.Count>0)
            {
                var c=file.Dequeue();
                foreach(var v in voisins)
                {
                    var n=c+v;
                    if(Mathf.Abs(n.x)>40 || n.y< -32 || n.y>34 || vus.Contains(n) || !Libre(n)) continue;
                    vus.Add(n); file.Enqueue(n);
                }
            }
            foreach(var m in Maisons)
            {
                if(!tous.Any(t=>t.name==m.nom)) erreurs.Add("Bâtiment absent : "+m.nom);
                if(!vus.Contains(Vector2Int.RoundToInt(m.pied+Vector2.down))) erreurs.Add("Approche bloquée : "+m.nom);
            }
            return erreurs.Count==0?$"Validation OK : {Maisons.Length} bâtiments, aucune muraille, tous les seuils accessibles (rayon 0,28), {vus.Count} cellules parcourables, aucun script manquant."
                :string.Join("\n",erreurs);
        }

        public static string SauvegarderEtCapturer()
        {
            if(SceneManager.GetActiveScene().path!="Assets/Scenes/Village.unity" || EditorApplication.isPlaying) return "Ouvrir Village hors Play.";
            string rapport=Verifier(); if(!rapport.StartsWith("Validation OK")) return rapport;
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            CaptureVues.Capturer(new[]{
                new CaptureVues.Vue {nom="village_ouvert_ensemble",cible=new Vector2(75,148),taille=24},
                new CaptureVues.Vue {nom="village_ouvert_place",cible=new Vector2(75,149),taille=12f}
            });
            return rapport;
        }
    }
}
