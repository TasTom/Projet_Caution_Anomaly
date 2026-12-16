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
    /// Village ouvert construit avec des Tilemaps et les arbres du tutoriel.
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
            new Maison("Maison_du_bosquet","maison",-23,17,7)
        };
        static readonly Vector2[] Axe = { new Vector2(0,-32),new Vector2(-1,-20),new Vector2(1,-12),new Vector2(0,0),new Vector2(2,11),new Vector2(0,27),new Vector2(3,34) };


        static GameObject Creer(string nom,Transform parent)
        {
            var go=new GameObject(nom); SceneManager.MoveGameObjectToScene(go,parent.gameObject.scene);
            go.transform.SetParent(parent,false); return go;
        }

        /// <summary>Import Unity natif ; les sous-sprites existants gardent leur GUID.</summary>
        public static string Importer() => VillageTuiles.Importer();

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

        static void Batiment(Transform parent,Maison m)
        {
            int largeur=m.art=="maison"?5:7;
            VillageTuiles.Batir(parent,m.nom,Centre+m.pied,largeur,m.art!="maison");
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
                VillageTuiles.PoserArbre(parent,Centre+p,1+rng.Next(3));
                Poser("PF Props Bush T2",p.x-1.2f,p.y-0.3f,1.1f);
            }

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

        public static string Construire()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!="Assets/Scenes/Village.unity" || EditorApplication.isPlaying)
                throw new InvalidOperationException("Ouvrir Village hors mode Play.");
            if(AssetDatabase.LoadAssetAtPath<UnityEngine.Tilemaps.Tile>(VillageTuiles.Dossier+"Mur_Enduit.asset")==null)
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
                VillageTuiles.PoserSol(terrain,Centre,Chemin);
                foreach(var m in Maisons) Batiment(maisons,m);
                Decor(decor);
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
                new CaptureVues.Vue {nom="village_tuiles_ensemble",cible=new Vector2(75,148),taille=24},
                new CaptureVues.Vue {nom="village_tuiles_place",cible=new Vector2(75,149),taille=12f},
                new CaptureVues.Vue {nom="village_tuiles_detail",cible=new Vector2(65,153),taille=5f}
            });
            return rapport;
        }
    }
}
