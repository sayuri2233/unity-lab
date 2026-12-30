namespace AssetCourse.Stage03
{
    // 实验 5 可以修改这个文件。

    public interface IReward
    {
        string Describe();
    }

    /// <summary>RewardBoard 里直接 new 了它。</summary>
    public class GoldReward : IReward
    {
        public string Describe() => "金币 ×100";
    }

    /// <summary>代码里没有任何地方直接用到它，只在配置里写了类名字符串。</summary>
    public class GemReward : IReward
    {
        public string Describe() => "宝石 ×5";
    }
}
