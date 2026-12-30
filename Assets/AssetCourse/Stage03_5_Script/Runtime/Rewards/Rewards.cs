namespace AssetCourse.Stage035.Rewards
{
    public interface IReward
    {
        string Describe();
    }

    /// <summary>ScriptBoard 里直接 new 了它。</summary>
    public class GoldReward : IReward
    {
        public string Describe() => "金币 ×100";
    }

    /// <summary>只有场景里的类名字符串提到它。</summary>
    public class GemReward : IReward
    {
        public string Describe() => "宝石 ×5";
    }
}
