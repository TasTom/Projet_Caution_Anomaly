using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AttackArea : MonoBehaviour
{
    [Tooltip("Degats utilises si aucun PlayerAttack n'est trouve dans les parents.")]
    public float damage = 20f;

    private PlayerAttack playerAttack;

    /// <summary>
    /// Mobs deja touches par le coup en cours.
    ///
    /// Chaque mob porte DEUX Collider2D sur le meme GameObject. Sans ce suivi, un seul coup
    /// traversant les deux declenchait deux fois OnTriggerEnter2D, et les deux appels
    /// trouvaient le MobHealth : degats doubles.
    ///
    /// C'etait exactement le role de l'immunite de MobHealth (OnHitTime = 0,76 s). Mais cette
    /// immunite ne distinguait pas « deux colliders du meme coup » de « un deuxieme coup » :
    /// elle bloquait les deux. Or la cadence d'attaque du joueur (initialTimeAttack) est de
    /// 0,5 s, donc 0,76 > 0,5 : un clic sur deux etait jete en silence, et le DPS reel
    /// plafonnait a degats / 0,76 au lieu de degats / 0,5 — 34 % de degats perdus.
    ///
    /// Le suivi par coup rend l'immunite superflue pour l'attaque du joueur, ce qui permet de
    /// la faire redescendre sous 0,5 s (voir MobHealth.hitImmunityDuration).
    /// </summary>
    private readonly HashSet<MobHealth> dejaTouches = new HashSet<MobHealth>();

    private void Awake()
    {
        // Corrige : les degats venaient d'un 20 code en dur, alors que
        // PlayerAttack.attackDamage (reglable dans l'inspecteur) n'etait jamais lu.
        playerAttack = GetComponentInParent<PlayerAttack>();
    }

    /// <summary>
    /// Ouvre un nouveau coup. Appele par PlayerAttack.Attack() a chaque attaque.
    ///
    /// Sans cet appel, un mob touche par le coup precedent resterait dans `dejaTouches` et
    /// serait ignore POUR TOUJOURS : il ne prendrait plus jamais de degats.
    /// </summary>
    public void NouveauCoup()
    {
        dejaTouches.Clear();
    }

    private void OnTriggerEnter2D(Collider2D collider)
    {
        MobHealth mobHealthInstance = collider.GetComponent<MobHealth>();
        if (mobHealthInstance == null)
        {
            return;
        }

        // Un mob = un seul jeu de degats par coup, quels que soient les colliders touches.
        // HashSet.Add renvoie false si l'element y est deja : c'est le test et l'ajout en une fois.
        if (!dejaTouches.Add(mobHealthInstance))
        {
            return;
        }

        float appliedDamage = playerAttack != null ? playerAttack.attackDamage : damage;
        mobHealthInstance.TakeDamage(appliedDamage);
    }
}
