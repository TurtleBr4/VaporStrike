using UnityEngine;

public class VFX : MonoBehaviour
{
    public int lifetime = 100;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        if (lifetime > 0) lifetime--;

        if(lifetime <= 0 ) Destroy(gameObject);
    }

    public void SetLifetime(int newLife)
    {
        lifetime = newLife;
    }
}
