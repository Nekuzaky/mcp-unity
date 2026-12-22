using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace RavenLink
{
    sealed class ReviewState : ScriptableSingleton<ReviewState>
    {
        public int BaseGroup = -1;
        public List<ReviewChange> Changes = new List<ReviewChange>();
        public List<GameObject> Made = new List<GameObject>();

        public void Clear()
        {
            BaseGroup = -1;
            Changes.Clear();
            Made.Clear();
        }
    }
}
