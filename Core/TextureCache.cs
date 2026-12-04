using UnityEngine;

using BetterLegacy.Core.Helpers;

namespace BetterLegacy.Core
{
    public class TextureCache
    {
        public TextureCache(string path, Texture2D texture, Sprite sprite, FilterMode filterMode, TextureWrapMode wrapMode)
        {
            this.path = path;
            this.texture = texture;
            this.sprite = sprite;
            this.filterMode = filterMode;
            this.wrapMode = wrapMode;
        }

        public TextureCache(string path, Sprite sprite) : this(path, sprite.texture, sprite, sprite.texture.filterMode, sprite.texture.wrapMode) { }
        
        public TextureCache(string path, Texture2D texture) : this(path, texture, null, texture.filterMode, texture.wrapMode) { }

        public string path;
        public Texture2D texture;
        public Sprite sprite;
        public FilterMode filterMode;
        public TextureWrapMode wrapMode;

        public override int GetHashCode() => CoreHelper.CombineHashCodes(path, texture, filterMode, wrapMode);

        public override bool Equals(object obj)
            => obj is TextureCache other
                && path == other.path
                && texture == other.texture
                && sprite == other.sprite
                && filterMode == other.filterMode
                && wrapMode == other.wrapMode;
    }
}
