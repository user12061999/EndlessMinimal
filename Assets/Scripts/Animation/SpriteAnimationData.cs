using System;
using System.Collections.Generic;
using UnityEngine;

namespace BerserkIdle.Animation
{
    [Serializable]
    public class SpriteAnimationClipData
    {
        public string clipName = "Default";
        public float frameRate = 12f;
        public bool loop = true;
        public Sprite[] frames;
    }

    /// <summary>
    /// ScriptableObject storing baked sprite frames for lightweight mob animations.
    /// Replaces Unity Animator to achieve 60 FPS with 100+ active mobs.
    /// </summary>
    [CreateAssetMenu(fileName = "NewSpriteAnimationData", menuName = "Berserk Idle/Sprite Animation Data")]
    public class SpriteAnimationData : ScriptableObject
    {
        public List<SpriteAnimationClipData> clips = new List<SpriteAnimationClipData>();

        public SpriteAnimationClipData GetClip(string name)
        {
            if (clips == null) return null;
            for (int i = 0; i < clips.Count; i++)
            {
                if (clips[i] != null && clips[i].clipName.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    return clips[i];
                }
            }
            return null;
        }

        public bool TryGetClip(string name, out SpriteAnimationClipData clip)
        {
            clip = GetClip(name);
            return clip != null;
        }
    }
}
