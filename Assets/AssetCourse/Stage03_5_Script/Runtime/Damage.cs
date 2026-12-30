namespace AssetCourse.Stage035
{
    /// <summary>实验 3 追踪的就是 Calculate，看它从 C# 一步步变成机器码。</summary>
    public static class Damage
    {
        public static int Calculate(int attack, int defense)
        {
            var value = attack * 3 - defense;
            return value > 1 ? value : 1;
        }

        /// <summary>没有任何地方调用。</summary>
        public static int NeverCalled(int value) => value + 12345;

#if UNITY_EDITOR
        /// <summary>只在 Editor 里存在。</summary>
        public static string EditorOnlyNote() => "这个方法不会进包";
#endif
    }
}
