using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Ade_Framework;

[CreateAssetMenu(fileName = "New PathData", menuName = "MyTools/PathData")]
public class PathData : ScriptableObject
{
    public List<string> resourceName = new();

    public List<string> resourcePath = new();

    public Dictionary<string, string> resourceKeyValue;
    public void Init()
    {
        resourceKeyValue = new Dictionary<string, string>();
        for (int i = 0; i < resourceName.Count; i++)
        {
            resourceKeyValue[resourceName[i]] = resourcePath[i];
        }
    }

}
