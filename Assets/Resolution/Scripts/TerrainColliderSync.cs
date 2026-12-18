using UnityEngine;
using UnityEngine.SceneManagement;

// 씬이 로드될 때마다, 켜져 있는 TerrainCollider가 같은 오브젝트의 Terrain과
// 동일한 TerrainData를 쓰도록 맞춥니다. 보이는 지형과 충돌 지형이 어긋나
// 플레이어가 바닥 아래로 떨어지는 문제를 막습니다.
public static class TerrainColliderSync
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void SyncInitialScene()
    {
        SyncAll();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        SyncAll();
    }

    private static void SyncAll()
    {
        foreach (Terrain terrain in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include))
        {
            if (terrain == null || terrain.terrainData == null) continue;
            TerrainCollider collider = terrain.GetComponent<TerrainCollider>();
            if (collider == null || !collider.enabled) continue;
            if (collider.terrainData == terrain.terrainData) continue;

            Debug.LogWarning($"[TerrainColliderSync] '{terrain.name}' collider used '{(collider.terrainData != null ? collider.terrainData.name : "none")}', synced to '{terrain.terrainData.name}'.");
            collider.terrainData = terrain.terrainData;
        }
    }
}
