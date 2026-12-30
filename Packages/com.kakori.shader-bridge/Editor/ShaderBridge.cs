using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kakori.ShaderBridge
{
    /// <summary>
    /// 通过 Library/KakoriShader 下的文件与 VS Code 扩展通信：扩展写 request.json，这里编译后写 result.json。
    /// 用文件而不是端口：不需要网络权限，domain reload 后也能接着处理没做完的请求。
    /// </summary>
    [InitializeOnLoad]
#if UNITY_7000_0_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    internal static class ShaderBridge
    {
        private const int Protocol = 1;
        private const double PollSeconds = 0.15;

        private static readonly string Folder = Path.GetFullPath("Library/KakoriShader");
        private static readonly string RequestPath = Path.Combine(Folder, "request.json");
        private static readonly string ResultPath = Path.Combine(Folder, "result.json");
        private static readonly string StatePath = Path.Combine(Folder, "bridge.json");

        private static double nextPoll;
        private static CompileJob job;

        static ShaderBridge()
        {
            // 导入 worker 也会执行 InitializeOnLoad，它们不该抢请求。
            if (AssetDatabase.IsAssetImportWorkerProcess()) return;
            Directory.CreateDirectory(Folder);
            Write(StatePath, JsonUtility.ToJson(new State { protocol = Protocol, pid = System.Diagnostics.Process.GetCurrentProcess().Id, unity = Application.unityVersion }));
            EditorApplication.update += Tick;
            EditorApplication.quitting += () => { try { File.Delete(StatePath); } catch (IOException) { } };
        }

        private static void Tick()
        {
            if (EditorApplication.timeSinceStartup >= nextPoll)
            {
                nextPoll = EditorApplication.timeSinceStartup + PollSeconds;
                Poll();
            }
            // 正在编译脚本或刷新资源时导入会失败或阻塞，等空闲再继续。
            if (job == null || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            var finished = false;
            try { finished = job.Step(); }
            catch (Exception e) { job.Result.error = e.GetType().Name + ": " + e.Message; finished = true; }
            if (!finished) return;
            Write(ResultPath, JsonUtility.ToJson(job.Result));
            job = null;
        }

        private static void Poll()
        {
            if (!File.Exists(RequestPath)) return;
            try
            {
                var request = JsonUtility.FromJson<Request>(File.ReadAllText(RequestPath, Encoding.UTF8));
                // 请求文件保留到结果写出之后由扩展删除；同一个 id 只处理一次，新的 id 直接取代旧的。
                if (request == null || string.IsNullOrEmpty(request.id) || request.id == SessionState.GetString("Kakori.LastDone", "") || request.id == job?.Result.id) return;
                job = new CompileJob(request);
            }
            catch (IOException) { /* 扩展正在写，下次再读 */ }
            catch (ArgumentException) { /* 内容不完整 */ }
        }

        /// <summary>先写临时文件再替换，保证对方不会读到半个文件。</summary>
        private static void Write(string path, string text)
        {
            var temp = path + ".tmp";
            File.WriteAllText(temp, text, new UTF8Encoding(false));
            for (var attempt = 0; ; attempt++)
            {
                try
                {
                    if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
                    break;
                }
                catch (IOException) when (attempt < 5) { System.Threading.Thread.Sleep(10); }
            }
            if (path == ResultPath) SessionState.SetString("Kakori.LastDone", job.Result.id);
        }
    }

    /// <summary>一次编译请求。每次 Step 最多编译一个变体，避免长时间卡住 Editor。</summary>
    internal sealed class CompileJob
    {
        private static readonly ShaderType[] Stages = { ShaderType.Vertex, ShaderType.Fragment, ShaderType.Geometry, ShaderType.Hull, ShaderType.Domain };

        private struct Variant { public int Pass; public ShaderType Stage; public string[] Keywords; }

        internal readonly Result Result;
        private readonly Request request;
        private readonly Dictionary<string, Message> merged = new Dictionary<string, Message>();
        private readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        private Queue<Variant> queue;
        private Shader shader;
        private ShaderData.Subshader subshader;

        internal CompileJob(Request request)
        {
            this.request = request;
            Result = new Result { id = request.id, unity = Application.unityVersion };
        }

        /// <returns>全部完成时为 true。</returns>
        internal bool Step()
        {
            if (queue == null)
            {
                Prepare();
                if (Result.error == null && queue.Count > 0) return false;
            }
            else if (queue.Count > 0)
            {
                Compile(queue.Dequeue());
                if (queue.Count > 0) return false;
            }
            Result.messages = merged.Values.ToArray();
            Result.ms = (int)clock.ElapsedMilliseconds;
            return true;
        }

        private void Prepare()
        {
            queue = new Queue<Variant>();
            // 先导入改过的 include，再导入 shader，否则可能用到旧内容。
            foreach (var path in (request.changed ?? Array.Empty<string>()).Where(p => p != request.shader).Append(request.shader))
                if (File.Exists(Path.GetFullPath(path))) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);

            var asset = AssetDatabase.LoadMainAssetAtPath(request.shader);
            if (asset is ComputeShader compute)
            {
                CompileCompute(compute);
                return;
            }
            shader = asset as Shader;
            if (shader == null) { Result.error = "Unity 里没有这个 shader：" + request.shader; return; }
            Add(ShaderUtil.GetShaderMessages(shader), null, null);
            // ShaderLab 本身解析失败时，Unity 会换成报错用的替代 shader，再编译它没有意义。
            if (merged.Values.Any(m => m.error && m.message.StartsWith("Parse error", StringComparison.Ordinal))) return;

            var data = ShaderUtil.GetShaderData(shader);
            if (data == null || data.SerializedSubshaderCount == 0) return;
            // SubshaderCount 还包括 Fallback 带来的 SubShader；当前管线不匹配时生效的可能正是它们，那不是用户在写的代码。
            var index = data.ActiveSubshaderIndex >= 0 && data.ActiveSubshaderIndex < data.SerializedSubshaderCount ? data.ActiveSubshaderIndex : 0;
            subshader = data.GetSubshader(index);
            for (var p = 0; p < subshader.PassCount; p++)
            {
                var pass = subshader.GetPass(p);
                foreach (var stage in Stages)
                {
                    if (!pass.HasShaderStage(stage)) continue;
                    // 每个 pass 声明的 keyword 不同，多传会被当成未知宏，所以只保留它认识的。
                    var known = new HashSet<string>(ShaderUtil.GetPassKeywords(shader, new PassIdentifier((uint)index, (uint)p), stage).Select(k => k.name));
                    queue.Enqueue(new Variant { Pass = p, Stage = stage, Keywords = (request.keywords ?? Array.Empty<string>()).Where(known.Contains).ToArray() });
                }
            }
        }

        /// <summary>compute 的 kernel 用到时才编译，且默认异步；这里逐个同步触发，否则拿不到错误信息。只覆盖默认 keyword。</summary>
        private void CompileCompute(ComputeShader compute)
        {
            var async = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            try
            {
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(Path.GetFullPath(request.shader)), @"^[ \t]*#pragma[ \t]+kernel[ \t]+(\w+)", System.Text.RegularExpressions.RegexOptions.Multiline))
                {
                    if (!compute.HasKernel(m.Groups[1].Value)) continue;
                    compute.IsSupported(compute.FindKernel(m.Groups[1].Value));
                    Result.compiled++;
                }
            }
            finally { ShaderUtil.allowAsyncCompilation = async; }
            Add(ShaderUtil.GetComputeShaderMessages(compute), null, null);
        }

        private void Compile(Variant v)
        {
            var pass = subshader.GetPass(v.Pass);
            GetTarget(out var platform, out var target);
            var info = pass.CompileVariant(v.Stage, v.Keywords, platform, target);
            Result.compiled++;
            Add(info.Messages, string.IsNullOrEmpty(pass.Name) ? "Pass " + v.Pass : pass.Name, v.Stage.ToString());
        }

        private void GetTarget(out ShaderCompilerPlatform platform, out BuildTarget target)
        {
            var android = EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android;
            switch (request.platform)
            {
                case "vulkan": platform = ShaderCompilerPlatform.Vulkan; target = android ? BuildTarget.Android : BuildTarget.StandaloneWindows64; break;
                case "metal": platform = ShaderCompilerPlatform.Metal; target = BuildTarget.StandaloneOSX; break;
                case "glcore": platform = ShaderCompilerPlatform.OpenGLCore; target = BuildTarget.StandaloneWindows64; break;
                case "gles3": platform = ShaderCompilerPlatform.GLES3x; target = BuildTarget.Android; break;
                default: platform = ShaderCompilerPlatform.D3D; target = BuildTarget.StandaloneWindows64; break;
            }
        }

        /// <summary>同一处错误会在多个 pass / 阶段里重复出现，合并成一条并记下来源。</summary>
        private void Add(IEnumerable<ShaderMessage> messages, string pass, string stage)
        {
            foreach (var m in messages ?? Enumerable.Empty<ShaderMessage>())
            {
                var key = m.file + "|" + m.line + "|" + m.message;
                if (!merged.TryGetValue(key, out var item)) merged[key] = item = new Message { file = m.file, line = m.line, message = m.message, details = m.messageDetails, error = m.severity == ShaderCompilerMessageSeverity.Error, where = Array.Empty<string>() };
                var place = pass == null ? null : pass + " / " + stage;
                if (place != null && !item.where.Contains(place)) item.where = item.where.Append(place).ToArray();
            }
        }
    }

    [Serializable] internal sealed class State { public int protocol; public int pid; public string unity; }
    [Serializable] internal sealed class Request { public string id; public string shader; public string[] changed; public string[] keywords; public string platform; }
    [Serializable] internal sealed class Message { public string file; public int line; public string message; public string details; public bool error; public string[] where; }
    [Serializable] internal sealed class Result { public string id; public string unity; public string error; public int compiled; public int ms; public Message[] messages = Array.Empty<Message>(); }
}
