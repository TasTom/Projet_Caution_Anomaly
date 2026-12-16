using System.Text;
using UnityEditor;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Ajoute un calque de tri POUR L'OMBRE DU CAMP, et le place au bon rang.
    ///
    /// LE PROBLEME, et pourquoi l'ombre est restee desactivee.
    ///
    /// Le projet a un calque de tri « Shadow », et `PoserLOmbreDuCamp` s'y accrochait. Mais
    /// il est le DERNIER de la liste — rang 9, apres le joueur (8). Une ombre posee la
    /// passerait donc PAR-DESSUS le joueur et les mobs : le personnage serait aplatì des
    /// qu'il marche dans une zone ombree.
    ///
    /// D'ou la couche laissee inactive, et un outil de maquette qui ne sert qu'aux captures.
    /// C'etait une demi-solution qui a dure trop longtemps : le mur a maintenant une ombre
    /// juste, et personne ne la voit en jeu.
    ///
    /// OU DOIT SE PLACER UNE OMBRE PORTEE. L'ordre du projet :
    ///
    ///     Sol (1)  Mur (2)  Props (3)  Props_Solide (4)  Ombre_Mob (5)
    ///     Mobs (6)  UI (7)  Player (8)  Shadow (9)
    ///
    /// Une ombre du decor tombe sur le SOL. Elle doit donc etre :
    ///
    ///   - AU-DESSUS de Sol  — sinon elle ne s'affiche pas, elle est sous le pave ;
    ///   - AU-DESSUS de Mur  — le mur deborde sur deux cellules au nord de sa base, et
    ///                         l'ombre qui longe son pied doit passer par-dessus cette
    ///                         partie-la, sans quoi elle serait coupee par le mur ;
    ///   - SOUS Props        — un tonneau pose dans l'ombre doit rester eclaire ;
    ///   - SOUS Mobs/Player  — sans quoi le personnage serait aplatì.
    ///
    /// Le seul rang qui satisfait les quatre est ENTRE « Mur » et « Props ». On y place donc
    /// un nouveau calque, « Ombre_Sol », et on y accroche la couche du camp.
    ///
    /// POURQUOI CE N'EST PAS FAIT A LA MAIN. `TagManager.asset` est un fichier YAML de
    /// ProjectSettings, et son `uniqueID` est un hash : l'ecrire a la main reviendrait a
    /// inventer un identifiant, que Unity dedouble ou ignore selon son humeur. On passe par
    /// `SerializedObject`, qui demande a Unity de creer le calque lui-meme — et qui insere
    /// a la position voulue, ce que l'inspecteur ne sait pas faire.
    /// </summary>
    public static class AjouterLeCalqueOmbre
    {
        const string NOM = "Ombre_Sol";
        const string APRES = "Mur";     // le calque devant lequel on s'insere

        [MenuItem("Caution Anomaly/46. Ajouter le calque de tri de l'ombre")]
        public static void Menu() { Debug.Log(Executer()); }

        public static string Executer()
        {
            var sb = new StringBuilder();

            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0)
            {
                sb.AppendLine("TagManager.asset introuvable.");
                return sb.ToString();
            }

            var so = new SerializedObject(assets[0]);
            var calques = so.FindProperty("m_SortingLayers");
            if (calques == null)
            {
                sb.AppendLine("m_SortingLayers introuvable dans TagManager.");
                return sb.ToString();
            }

            // --- 1. NETTOYER LES ENTREES MORT-NEES, ET C'EST LA PREMIERE CHOSE A FAIRE ---
            //
            // Une entree portant le bon nom mais l'identifiant 0 se relit comme « Default ».
            // Elle occupe un rang, decale tous les calques suivants, et fait apparaitre un
            // « Default » en plein milieu de la liste.
            //
            // On la retire AVANT de compter ou d'inserer, et pas apres : sinon elle fausse
            // le calcul de position, et la verification « le calque est-il deja la ? » la
            // prendrait pour la bonne entree. C'est precisement ce qui s'est produit — le
            // nettoyage etait place apres une sortie anticipee, et ne tournait jamais.
            int retires = Nettoyer(calques, so);
            if (retires > 0)
            {
                sb.AppendLine(retires + " entree(s) morte(s) retiree(s) : un calque nomme « "
                            + NOM + " » mais identifie 0 se relit « Default ».");
                sb.AppendLine();
            }

            // --- 2. Le calque existe-t-il, avec un identifiant VALIDE ? ----------------
            bool nomPresent = false;
            for (int i = 0; i < calques.arraySize; i++)
                if (calques.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == NOM)
                    nomPresent = true;

            if (nomPresent)
            {
                sb.AppendLine("Le calque « " + NOM + " » existe, identifiant valide. Rien a ajouter.");
                sb.AppendLine();
                sb.AppendLine(Ranger());
                return sb.ToString();
            }

            // --- 3. OU L'INSERER : juste apres « Mur » ---------------------------------
            int position = calques.arraySize;
            for (int i = 0; i < calques.arraySize; i++)
                if (calques.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == APRES)
                    position = i + 1;

            calques.InsertArrayElementAtIndex(position);

            var neuf = calques.GetArrayElementAtIndex(position);
            neuf.FindPropertyRelative("name").stringValue = NOM;

            // L'IDENTIFIANT, et c'est lui qui compte — pas le nom.
            //
            // Un calque de tri est identifie par un `uniqueID`, et Unity resout les
            // references PAR ID, pas par nom ni par position. Laisser 0 — la valeur que
            // l'insertion laisse — revient a designer le calque « Default », qui porte
            // justement l'ID 0.
            //
            // Le symptome est trompeur : le fichier ecrit sur disque porte bien
            // « name: Ombre_Sol », mais `SortingLayer.layers` le relit comme « Default »,
            // et toute reference au calque s'accroche au fond de la scene. C'est le genre de
            // defaut qui se voit sur une capture — l'ombre passe sous tout — et jamais dans
            // le code, ou le nom est correct partout.
            //
            // `NameToID` rend l'identifiant qu'Unity attribuerait a ce nom : c'est le seul
            // moyen d'obtenir une valeur coherente sans la calculer soi-meme.
            int id = SortingLayer.NameToID(NOM);

            // Si le nom est inconnu de Unity — ce qui arrive avant que le calque existe —
            // `NameToID` peut renvoyer 0. On retombe alors sur un hachage deterministe du
            // nom : n'importe quelle valeur convient, du moment qu'elle est stable, non nulle,
            // et differente de celle des autres calques.
            if (id == 0)
            {
                unchecked
                {
                    id = 17;
                    foreach (char c in NOM) id = id * 31 + c;
                    if (id == 0) id = 1;
                }
            }

            neuf.FindPropertyRelative("uniqueID").intValue = id;
            neuf.FindPropertyRelative("locked").boolValue = false;

            // On verifie qu'aucun AUTRE calque ne porte deja cet identifiant : deux calques
            // de meme ID, et Unity en ignore un des deux sans rien dire.
            int doublons = 0;
            for (int i = 0; i < calques.arraySize; i++)
            {
                if (i == position) continue;
                if (calques.GetArrayElementAtIndex(i).FindPropertyRelative("uniqueID").intValue == id)
                    doublons++;
            }

            if (doublons > 0)
            {
                sb.AppendLine("  >>> l'identifiant " + id + " est deja pris par " + doublons
                            + " calque(s). Choisir un autre nom.");
                return sb.ToString();
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();

            // Un rafraichissement explicite : Unity met les calques en cache, et le nouveau
            // n'apparait pas dans `SortingLayer.layers` tant qu'on ne l'a pas relu.
            AssetDatabase.Refresh();

            sb.AppendLine("calque « " + NOM + " » insere au rang " + position
                        + ", identifiant " + id + ".");
            sb.AppendLine();
            sb.AppendLine(Ranger());
            return sb.ToString();
        }

        /// <summary>
        /// Retire les calques nommes « Ombre_Sol » dont l'identifiant est 0.
        ///
        /// On parcourt A REBOURS : supprimer un element decale tous les suivants, et une
        /// boucle croissante en sauterait un sur deux. C'est le bug classique de la
        /// suppression dans une liste, et il ne se voit que quand il y a plusieurs elements
        /// a retirer.
        /// </summary>
        static int Nettoyer(SerializedProperty calques, SerializedObject so)
        {
            int retires = 0;

            for (int i = calques.arraySize - 1; i >= 0; i--)
            {
                var e = calques.GetArrayElementAtIndex(i);
                string nom = e.FindPropertyRelative("name").stringValue;
                int identifiant = e.FindPropertyRelative("uniqueID").intValue;

                if (nom == NOM && identifiant == 0)
                {
                    calques.DeleteArrayElementAtIndex(i);
                    retires++;
                }
            }

            if (retires > 0)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            return retires;
        }

        static string Ranger()
        {
            var sb = new StringBuilder();
            sb.AppendLine("  === CALQUES DE TRI, DANS L'ORDRE ===");
            sb.AppendLine();

            var layers = SortingLayer.layers;
            for (int i = 0; i < layers.Length; i++)
            {
                string marque = layers[i].name == NOM ? "   <<< l'ombre du camp"
                              : layers[i].name == APRES ? "   (le mur)"
                              : layers[i].name == "Props" ? "   (les props)"
                              : "";
                sb.AppendLine("    " + i + "   " + layers[i].name + marque);
            }

            sb.AppendLine();
            sb.AppendLine("  L'ombre doit etre ENTRE « Mur » et « Props » : au-dessus du sol");
            sb.AppendLine("  et du mur pour qu'on la voie, sous les props et sous le joueur");
            sb.AppendLine("  pour ne rien aplatir.");
            return sb.ToString();
        }
    }
}
