using System.Collections;
using System.Collections.Generic;
using Unity.Loading;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SetScene : MonoBehaviour
{
    public void SceneLoader(int id)
    {
        SceneManager.LoadSceneAsync(id);
    }
}
