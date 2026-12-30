using System;
using System.Reflection.Emit;

namespace AssetCourse.Stage035
{
    /// <summary>
    /// 实验 6 的事故现场：Editor 里正常，IL2CPP 包里报错。
    /// 需求：按配置里的倍率 rate，得到计算“攻击 × rate − 防御”的函数。
    /// </summary>
    public static class DamageFormula
    {
        public static Func<int, int, int> Create(int rate)
        {
            // 同事听说“运行时生成代码最快”，于是现场拼出了一个方法。
            var method = new DynamicMethod("Formula", typeof(int), new[] { typeof(int), typeof(int) });
            var il = method.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldc_I4, rate);
            il.Emit(OpCodes.Mul);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Sub);
            il.Emit(OpCodes.Ret);
            return (Func<int, int, int>)method.CreateDelegate(typeof(Func<int, int, int>));
        }
    }
}
