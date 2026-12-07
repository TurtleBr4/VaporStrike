using UnityEngine;

public class VFXManager : MonoBehaviour
{
    public static VFXManager instance;

    public int baseLifetime = 100;
    public GameObject VFXPrefab;
    public Sprite vfxPow;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        instance = this;
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public void SpawnVFX(Vector3 location)
    {
        GameObject newVFX = VFXPrefab;
        newVFX.GetComponent<VFX>().SetLifetime(baseLifetime);
        Instantiate(newVFX, location, Quaternion.identity);
    }
    public void SpawnVFX(Vector3 location, float scale)
    {
        GameObject newVFX = VFXPrefab;
        newVFX.GetComponent<VFX>().SetLifetime(baseLifetime);
        newVFX = Instantiate(newVFX, location, Quaternion.identity);
        newVFX.transform.localScale = new Vector3(1,1,1) * scale;
    }
}
