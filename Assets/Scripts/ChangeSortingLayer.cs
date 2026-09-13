using UnityEngine;

public class ChangeSortingLayer : MonoBehaviour
{
    public string newSortingLayerName = "Default"; // Nom du nouveau Sorting Layer
    public GameObject[] objectsToChange; // Tableau des objets à modifier

    void Start()
    {
        ChangeSortingLayers();
    }

    void ChangeSortingLayers()
    {
        foreach (GameObject obj in objectsToChange)
        {
            Renderer renderer = obj.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.sortingLayerName = newSortingLayerName;
            }
        }
    }
}