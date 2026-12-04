using UnityEngine;
using UnityEngine.UI;

namespace RiseOn.Scene.Samples {
    public class SharedSpriteBinding : SceneVisualBinding {
        [SerializeField] protected Image logo;
        [SerializeField] protected CanvasGroup content;
        public Image Logo => logo;
        public CanvasGroup Content => content;
    }
}