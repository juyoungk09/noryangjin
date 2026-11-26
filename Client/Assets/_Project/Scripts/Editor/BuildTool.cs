using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Noryangjin.EditorTools
{
    public static class BuildTool
    {
        private const string ScenePath = "Assets/_Project/Scenes/Game.unity";
        private const string OutputFolder = "Builds/Windows";
        private const string ExeName = "NoryangjinSpring.exe";

        private const string HowToPlay =
@"노량진의 봄 - 실행 방법

1. NoryangjinSpring.exe 실행 (NoryangjinSpring_Data 폴더와 같은 위치에 있어야 함)
2. 군인 팀(연두색 체력)과 시민 팀(하늘색 체력)이 번갈아 플레이 (한 PC에서 2인)

[조작]
A / D        이동
Space        점프
마우스       조준
좌클릭       공격 (수류탄: 누르고 있다가 놓기)
1 / 2 / 휠   무기 선택
Tab          같은 팀 다음 캐릭터 (공격 전)
F2           턴 넘기기
우클릭       그 자리 폭발 (테스트용)
R            게임 종료 후 다시 하기
Alt + F4     종료

[무기]
군인: 수류탄(튕기다 3초 뒤 폭발), 총(3연발 직선)
시민: 야구방망이(큰 넉백), 야전삽(땅 파기)

[규칙]
턴 15초, 공격 1번 후 3초 후퇴
HP 0 또는 맵 아래로 떨어지면 사망
상대 팀을 모두 쓰러뜨리면 승리

[알고리즘 확인]
- 시작 위치(셔플): 실행할 때마다 캐릭터 8명이 다른 자리에 섞여서 섬
- 떠 있는 땅(BFS): 언덕 옆면 아래를 우클릭으로 여러 번 파서 굴을 만들면, 위쪽 땅이 바닥과 끊기는 순간 무너짐
";

        [MenuItem("Noryangjin/Windows 빌드 (제출용)", priority = 300)]
        public static void BuildWindows()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!File.Exists(ScenePath))
            {
                EditorUtility.DisplayDialog("빌드", $"씬이 없습니다: {ScenePath}", "확인");
                return;
            }

            PlayerSettings.productName = "노량진의 봄";
            PlayerSettings.companyName = "Noryangjin";
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1440;
            PlayerSettings.defaultScreenHeight = 810;
            PlayerSettings.resizableWindow = true;

            string exePath = Path.Combine(OutputFolder, ExeName);
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result != BuildResult.Succeeded)
            {
                EditorUtility.DisplayDialog("빌드 실패", $"결과: {summary.result}\n에러 {summary.totalErrors}개 (Console 확인)", "확인");
                return;
            }

            File.WriteAllText(Path.Combine(OutputFolder, "조작법.txt"), HowToPlay, System.Text.Encoding.UTF8);

            string full = Path.GetFullPath(OutputFolder);
            Debug.Log($"[BuildTool] 빌드 성공: {full} ({summary.totalSize / (1024 * 1024)} MB, {summary.totalTime.TotalSeconds:0}초)");
            EditorUtility.DisplayDialog("빌드 성공",
                $"{full}\n\n이 폴더를 통째로 압축해서 제출하세요.\n(exe만 따로 보내면 실행되지 않습니다)", "확인");
            EditorUtility.RevealInFinder(Path.Combine(full, ExeName));
        }
    }
}
