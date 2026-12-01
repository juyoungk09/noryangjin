using System;

namespace Noryangjin.UI
{
    [Serializable]
    public class StoryData
    {
        public PortraitAlias[] aliases = Array.Empty<PortraitAlias>();
        public StoryScene[] scenes = Array.Empty<StoryScene>();
    }

    [Serializable]
    public class PortraitAlias
    {
        public string id;
        public string use;
    }

    [Serializable]
    public class StoryScene
    {
        public string id;
        public StoryLine[] lines = Array.Empty<StoryLine>();
    }

    [Serializable]
    public class StoryLine
    {
        public string speaker;
        public string name;
        public string text;
        public string left;
        public string right;
        public string bg;
    }
}
