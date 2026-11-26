using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Distortion.Quest
{
    public enum LaunchMode { Automatic, NewGame, Continue }

    public static class QuestLaunch
    {
        public static LaunchMode Mode { get; set; }
        public static LaunchMode TakeMode()
        {
            var value = Mode;
            Mode = LaunchMode.Automatic;
            return value;
        }
    }

    public sealed class SaveRepository
    {
        public static string DefaultPath => Path.Combine(Application.persistentDataPath, "quest-v1.json");
        private readonly string path;
        public SaveRepository(string path = null) => this.path = path ?? DefaultPath;

        public QuestState Load(string chapterId = null)
        {
            return Read(path, chapterId) ?? Read(path + ".bak", chapterId);
        }

        public bool ResetForNewGame(out string archivePath)
        {
            archivePath = null;
            var moved = new List<(string source, string destination)>();
            try
            {
                string main = Path.GetFullPath(path);
                string[] candidates = { main + ".bak", main + ".tmp", main };
                if (!Array.Exists(candidates, File.Exists)) return true;

                string archive = Path.Combine(Path.GetDirectoryName(main), "previous-runs",
                    DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(archive);
                foreach (string source in candidates)
                {
                    if (!File.Exists(source)) continue;
                    string destination = Path.Combine(archive, Path.GetFileName(source));
                    File.Move(source, destination);
                    moved.Add((source, destination));
                }
                archivePath = archive;
                return true;
            }
            catch (Exception e)
            {
                for (int i = moved.Count - 1; i >= 0; i--)
                {
                    try
                    {
                        if (!File.Exists(moved[i].source))
                            File.Move(moved[i].destination, moved[i].source);
                    }
                    catch (Exception restoreError)
                    {
                        Debug.LogError("Не удалось вернуть сохранение: " + restoreError.Message);
                    }
                }
                Debug.LogError("Не удалось начать новую игру: " + e.Message);
                return false;
            }
        }

        private static QuestState Read(string file, string chapterId)
        {
            if (!File.Exists(file)) return null;
            try
            {
                var state = JsonUtility.FromJson<QuestState>(File.ReadAllText(file));
                if (state == null || state.version != 1 || string.IsNullOrWhiteSpace(state.chapterId)
                    || string.IsNullOrWhiteSpace(state.viewId)) return null;
                return chapterId == null || state.chapterId == chapterId ? state : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Не удалось прочитать сохранение: " + e.Message);
                return null;
            }
        }

        public bool Save(QuestState state)
        {
            string temporary = path + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                File.WriteAllText(temporary, JsonUtility.ToJson(state, true));
                if (File.Exists(path))
                    File.Replace(temporary, path, path + ".bak");
                else
                    File.Move(temporary, path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Не удалось сохранить прогресс: " + e.Message);
                return false;
            }
            finally
            {
                try { if (File.Exists(temporary)) File.Delete(temporary); }
                catch (IOException) { }
            }
        }
    }
}
