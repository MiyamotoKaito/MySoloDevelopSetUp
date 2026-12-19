#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace Template.Editor
{
    /// <summary>
    /// Template パッケージの依存関係をインストールするための拡張クラス。
    ///
    /// 実行タイミング：
    /// ー　エディタ起動後の遅延コールで1セッション1回だけ実行される（未導入の依存だけを追加する）。
    /// ー　Toolsメニューから手動実行可能。
    /// </summary>
    [InitializeOnLoad]
    internal static class DependencyInstaller
    {
        /// <summary>依存定義を読み込む対象パッケージ名</summary>
        private const string PACKAGE_NAME = "template";
        /// <summary>同一セッション内での多重実行を防ぐためのキー</summary>
        private const string SESSION_KEY = "TemplateDependencyInstalled";
        /// <summary>プロジェクト側の manifest.json</summary>
        private const string PROJECT_MANIFEST = "Packages/manifest.json";

        /// <summary>
        /// 静的コンストラクタ。
        /// Unityエディタの起動後に一度だけ呼び出され、依存関係のインストールを遅延実行するための設定を行う。
        /// </summary>
        static DependencyInstaller()
        {
            EditorApplication.delayCall += InstallOnLoad;
        }

        /// <summary>
        /// 手動実行用のメニューアイテム。
        /// Tools/Install Template Dependencies メニューから呼び出され、依存関係のインストール処理を実行する。
        /// </summary>
        [MenuItem("Tools/Install Template Dependencies")]
        private static void InstallFromMenu()
        {
            InstallDependencies(showLogs: true);
        }

        /// <summary>
        /// エディタ起動時の自動実行
        /// 1セッション内で一度だけ、依存関係のインストール処理を実行する。
        /// </summary>
        private static void InstallOnLoad()
        {
            if (SessionState.GetBool(SESSION_KEY, false))
                return;

            SessionState.SetBool(SESSION_KEY, true);
            InstallDependencies(showLogs: false);
        }

        /// <summary>
        /// Templateのmanifest.jsonから依存関係を読み込み、プロジェクトに未導入のパッケージだけをインストールする処理。
        /// semver は "package@version"、Git URL は URL をそのまま渡す。
        /// 複数の依存はまとめて1回の解決で追加する。
        /// </summary>
        /// <param name="showLogs">true の場合、結果のログ/警告を出力する。</param>
        private static void InstallDependencies(bool showLogs)
        {
            string path = FindTemplateManifestPath();
            if (path == null)
            {
                if (showLogs)
                    Debug.LogWarning($"[Template] {PACKAGE_NAME} の manifest.json が見つかりません。");
                return;
            }

            var installed = File.Exists(PROJECT_MANIFEST)
                ? ReadDependencies(Path.GetFullPath(PROJECT_MANIFEST))
                : new Dictionary<string, string>();

            var missing = ReadDependencies(path)
                .Where(dep => !installed.ContainsKey(dep.Key))
                .ToList();

            if (missing.Count == 0)
            {
                if (showLogs)
                    Debug.Log("[Template] 依存パッケージはすべて導入済みです。");
                return;
            }

            // Git URL の場合は URL 文字列そのまま、通常依存は package@version 形式で追加。
            string[] identifiers = missing
                .Select(dep => IsUrl(dep.Value) ? dep.Value : $"{dep.Key}@{dep.Value}")
                .ToArray();

            AddAndRemoveRequest request = Client.AddAndRemove(identifiers, null);
            WatchRequest(string.Join(", ", missing.Select(dep => dep.Key)), request, showLogs);
        }

        /// <summary>
        /// Template パッケージの manifest.json の絶対パスを返す。
        /// Git URL で入れた場合は Library/PackageCache 配下に置かれるため、PackageInfo から実体の場所を引く。
        /// </summary>
        private static string FindTemplateManifestPath()
        {
            var info = UnityEditor.PackageManager.PackageInfo.FindForAssetPath($"Packages/{PACKAGE_NAME}");
            string root = info != null ? info.resolvedPath : Path.GetFullPath($"Packages/{PACKAGE_NAME}");
            string path = Path.Combine(root, "manifest.json");
            return File.Exists(path) ? path : null;
        }

        /// <summary>バージョン指定ではなく URL（Git / file）で指定された依存かどうか。</summary>
        private static bool IsUrl(string value) =>
            value.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("git", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("ssh://", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("file:", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// AddAndRemoveRequestの完了を監視し、結果をログに出力する処理。
        /// 失敗は showLogs に関わらず常にエラーとして出す。
        /// </summary>
        /// <param name="ids">依存パッケージID（ログ表示用）。</param>
        /// <param name="request">Client.AddAndRemove の非同期リクエスト。</param>
        /// <param name="showLogs">成功時のログを出すかどうか。</param>
        private static void WatchRequest(string ids, AddAndRemoveRequest request, bool showLogs)
        {
            void Handler()
            {
                if (!request.IsCompleted)
                    return;

                EditorApplication.update -= Handler;
                // インストール成功
                if (request.Status == StatusCode.Success)
                {
                    if (showLogs)
                        Debug.Log($"[Template] Installed: {ids}");
                }
                // インストール失敗
                else if (request.Status == StatusCode.Failure)
                {
                    Debug.LogError($"[Template] Install Failed: {ids}\n{request.Error?.message}");
                }
            }
            EditorApplication.update += Handler;
        }

        /// <summary>
        /// manifest.json文字列から dependencies　ブロックを抽出し、
        /// "package": "versionOrUrl" の辞書に変換する
        /// </summary>
        /// <param name="manifestPath">読み取り対象 manifest.json のフルパス。</param>
        /// <returns>依存IDとバージョン/URLのマップ。</returns>
        private static Dictionary<string, string> ReadDependencies(string manifestPath)
        {
            var result = new Dictionary<string, string>();
            string json = File.ReadAllText(manifestPath);

            //manifest.jsonの中からdependencies(完全一致)を探す
            int key = json.IndexOf("\"dependencies\"", StringComparison.Ordinal);
            if (key < 0)
                return result;
            int open = json.IndexOf('{', key);
            if (open < 0)
                return result;
            int close = FindMatchingBrace(json, open);
            if (close < 0)
                return result;

            // dependenciesを行単位で分ける
            string block = json.Substring(open + 1, close - open - 1);
            foreach (string raw in block.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string line = raw.Trim().TrimEnd(',');
                if (string.IsNullOrEmpty(line))
                    continue;

                // URL に含まれる ":" で切らないよう、最初の ":" だけで分ける
                int colon = line.IndexOf(':');
                if (colon < 0)
                    continue;

                string keyText = line.Substring(0, colon).Trim().Trim('"');
                string valueText = line.Substring(colon + 1).Trim().Trim('"');
                if (!string.IsNullOrEmpty(keyText) && !string.IsNullOrEmpty(valueText))
                {
                    result[keyText] = valueText;
                }
            }
            return result;
        }

        /// <summary>
        /// 指定した開き波括弧に対応する閉じ波括弧のインデックスを返す。
        /// ネストされた JSON オブジェクトにも対応するため、深さカウンタで走査する。
        /// </summary>
        /// <param name="text">探索対象文字列。</param>
        /// <param name="open">開き波括弧の位置。</param>
        /// <returns>対応する閉じ波括弧位置。見つからなければ -1。</returns>
        private static int FindMatchingBrace(string text, int open)
        {
            int depth = 0;
            for (int i = open; i < text.Length; i++)
            {
                if (text[i] == '{')
                    depth++;
                else if (text[i] == '}')
                    depth--;
                if (depth == 0)
                    return i;
            }
            return -1;
        }
    }
}
#endif
