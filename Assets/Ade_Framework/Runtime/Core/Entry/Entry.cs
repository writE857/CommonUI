using UnityEngine;
using UnityEngine.SceneManagement;
using Ade_Framework;

public class Entry : MonoBehaviour
{
    private void Start()
    {
        DontDestroyOnLoad(gameObject);
        Init();
    }

    public void Init()
    {
        AdeSDK.Instance.Init(() =>
        {
            SceneManager.LoadScene(1);
        });
    }
}
