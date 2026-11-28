using System;

namespace SolarHarmony.Config
{
    [AttributeUsage(AttributeTargets.Class)]
    public class RegisterConfig : Attribute
    {
        public string Category { get; } 
        public bool EditorOnly { get; }

        public RegisterConfig(string category = null, bool editorOnly = false)
        {
            Category = category;
            EditorOnly = editorOnly;
        }
    }
}
