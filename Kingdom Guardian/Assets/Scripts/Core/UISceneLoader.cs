using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace KingdomGuardian.Core
{
    /// <summary>
    /// 在玩法场景启动后以 Additive 方式加载 UI 场景，并保持玩法场景为活动场景。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UISceneLoader : MonoBehaviour
    {
        [SerializeField] private string uiSceneName = "UI";

        private IEnumerator Start()
        {
            var uiScene = SceneManager.GetSceneByName(uiSceneName);
            if (!uiScene.isLoaded)
            {
                var operation = SceneManager.LoadSceneAsync(uiSceneName, LoadSceneMode.Additive);
                if (operation != null)
                {
                    yield return operation;
                }
            }

            var gameplayScene = gameObject.scene;
            if (gameplayScene.IsValid() && gameplayScene.isLoaded)
            {
                SceneManager.SetActiveScene(gameplayScene);
            }
        }
    }
}
