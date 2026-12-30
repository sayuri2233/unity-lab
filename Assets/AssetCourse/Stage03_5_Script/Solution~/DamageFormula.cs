using System;

namespace AssetCourse.Stage035
{
    /// <summary>
    /// 实验 6 的参考答案。普通的 lambda 在打包时就编译好了，rate 作为数据带进去，运行时不产生新代码。
    /// </summary>
    public static class DamageFormula
    {
        public static Func<int, int, int> Create(int rate) => (attack, defense) => attack * rate - defense;
    }
}
