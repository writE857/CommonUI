using UnityEngine;

namespace Ade_Framework.Configuration
{
    /// <summary>The one Resources entry pointing at the selected game/environment profile.</summary>
    public sealed class AdeGameConfigSettings : ScriptableObject
    {
        public const string AssetPath = "Assets/Ade_Framework/Resources/ScriptableObject/AdeGameConfigSettings.asset";
        [InspectorName("当前游戏配置")]
        public AdeGameConfig activeGame;
    }
}
