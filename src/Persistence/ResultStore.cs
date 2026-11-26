using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using HeadMetrics.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Serialization;

namespace HeadMetrics.Persistence
{
    internal sealed class ResultStore
    {
        private readonly string directory;
        private readonly Action<string> warn;
        private Task pending = Task.CompletedTask;

        public ResultStore(string directory, Action<string> warn)
        {
            this.directory = directory;
            this.warn = warn;
        }

        // Completion and shutdown are both called by Unity on the main thread.
        public void Enqueue(SessionResult result)
        {
            pending = pending.ContinueWith(_ =>
            {
                try { Write(result); }
                catch (Exception ex) { warn($"Could not save session {result.Metadata.SessionId}: {ex}"); }
            }, TaskScheduler.Default);
        }

        public void Flush() => pending.GetAwaiter().GetResult();

        private void Write(SessionResult result)
        {
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, result.Metadata.SessionId.ToString("D") + ".json");
            var temporary = path + ".tmp";
            var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            try
            {
                using (stream)
                using (var text = new StreamWriter(stream, new UTF8Encoding(false)))
                using (var json = new JsonTextWriter(text))
                {
                    var serializer = new JsonSerializer { ContractResolver = new CamelCasePropertyNamesContractResolver() };
                    serializer.Converters.Add(new StringEnumConverter());
                    serializer.Serialize(json, new
                    {
                        SchemaVersion = 1, result.Metadata, result.Outcome, result.ValidSeconds,
                        result.SampleCount, result.Statistics, result.Series, result.Heatmap
                    });
                }
                File.Move(temporary, path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
