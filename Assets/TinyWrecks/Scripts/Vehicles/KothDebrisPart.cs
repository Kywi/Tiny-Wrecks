using UnityEngine;

namespace TinyWrecks.Vehicles
{
    /// <summary>
    /// Marks loose interactive rubber wheels and severed parts left behind on the arena
    /// during King of the Hill waves. Never triggers head knockouts and cleans up if dropped below -12m.
    /// </summary>
    public class KothDebrisPart : MonoBehaviour
    {
        private void FixedUpdate()
        {
            if (transform.position.y < -12f)
            {
                Destroy(gameObject);
            }
        }
    }
}
