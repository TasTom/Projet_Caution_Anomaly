using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Bounce : MonoBehaviour
{
    public float bounceForce = 20f;

    [Range(0f, 1f)]
    [Tooltip("Rebond du PhysicsMaterial2D (0 = aucun, 1 = rebond parfait).")]
    public float bounciness = 1f;

    private Rigidbody2D rb;
    public PhysicsMaterial2D slimeMaterial;

    // Start is called before the first frame update
    void Start()
    {
        rb = GetComponent<Rigidbody2D>();

        if (slimeMaterial != null)
        {
            // Corrige : bounciness doit rester dans [0,1].
            // L'ancien code y ecrivait bounceForce (20), une valeur hors bornes.
            slimeMaterial.bounciness = Mathf.Clamp01(bounciness);
        }
    }

    // Corrige : cette methode etait declaree a l'interieur de Update(),
    // Unity ne l'appelait donc jamais (script sans aucun effet en jeu).
    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (rb == null || collision.gameObject.layer != LayerMask.NameToLayer("Player"))
        {
            return;
        }

        // Corrige : `dir` n'etait jamais renseigne (toujours zero).
        // On utilise la normale de collision, comme le fait MobBasic.
        Vector2 direction = collision.contacts.Length > 0
            ? collision.contacts[0].normal
            : Vector2.up;

        rb.AddForce(direction.normalized * bounceForce, ForceMode2D.Impulse);
    }
}
