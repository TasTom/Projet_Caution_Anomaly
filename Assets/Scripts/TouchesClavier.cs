using UnityEngine.InputSystem;

/// <summary>
/// Lecture d'une touche clavier a partir d'un champ <see cref="Key"/> reglable a l'inspecteur.
///
/// Existe parce que la lecture directe <c>Keyboard.current[touche].wasPressedThisFrame</c>
/// cache deux pieges, et qu'il valait mieux les traiter a un seul endroit :
///
/// 1. <c>Keyboard.current</c> vaut null quand aucun clavier n'est branche — cas reel en WebGL
///    sur mobile, et en editeur quand le clavier est debranche a chaud.
/// 2. L'indexeur <c>Keyboard[Key]</c> LEVE une ArgumentOutOfRangeException au lieu de renvoyer
///    null (<c>Keyboard.cs</c>, indexeur <c>this[Key]</c>) : <see cref="Key.None"/> vaut 0 et
///    sort deja de la liste. Les champs de <see cref="DialogueUI"/> et <see cref="NpcDialogue"/>
///    etaient des <c>KeyCode</c> avant la migration vers l'Input System : une valeur comme
///    <c>KeyCode.Mouse0</c> (323) relue comme <c>Key</c> ferait planter <c>Update</c> a chaque
///    frame, sans le moindre message. On passe donc par <c>allKeys</c>, qui ne peut pas lever.
///
/// Regroupe ici plutot que recopie dans les deux scripts : c'est exactement la duplication qui
/// a fait diverger <c>MobBasic</c> et <c>MobChomp</c>, puis <c>BossManager</c> et <c>MusicBoss</c>.
/// </summary>
public static class TouchesClavier
{
    /// <summary>
    /// Vrai si la touche vient d'etre enfoncee cette frame.
    /// Faux — sans erreur — si aucun clavier n'est branche ou si la touche n'est pas lisible.
    /// </summary>
    /// <param name="touche">Touche reglee dans l'inspecteur.</param>
    public static bool Enfoncee(Key touche)
    {
        Keyboard clavier = Keyboard.current;
        if (clavier == null)
        {
            return false;
        }

        int index = (int)touche - 1;
        if (index < 0 || index >= clavier.allKeys.Count)
        {
            return false;
        }

        return clavier.allKeys[index].wasPressedThisFrame;
    }
}
