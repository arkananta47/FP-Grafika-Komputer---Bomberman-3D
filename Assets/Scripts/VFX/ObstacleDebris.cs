using UnityEngine;

/// <summary>
/// Serpihan yang muncul saat obstacle ini dihancurkan (mis. daun untuk pohon, kayu untuk peti).
/// Tanpa komponen ini ExplosionEffects memakai serpihan bawaannya.
/// </summary>
public class ObstacleDebris : MonoBehaviour
{
    public PooledEffect debris;
}
