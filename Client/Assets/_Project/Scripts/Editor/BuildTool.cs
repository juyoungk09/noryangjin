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
        private const string MenuScenePath = "Assets/_Project/Scenes/Menu.unity";
        private const string LobbyScenePath = "Assets/_Project/Scenes/Lobby.unity";
        private const string OutputFolder = "Builds/Windows";
        private const string ExeName = "NoryangjinSpring.exe";

        private const string HowToPlay =
@"노량진의 봄 - 실행 방법

1. NoryangjinSpring.exe 실행 (NoryangjinSpring_Data 폴더와 같은 위치에 있어야 함)
2. 시작 화면에서 모드 선택

[LAN 2인 (PC 2대, 같은 와이파이/공유기)]
- 방장: '방 만들기' → 화면에 뜬 내 IP를 참가자한테 알려주기 → 상대 들어오면 '게임 시작'
- 참가자: '참가하기' → 방장 IP 입력 → '접속'
- 방장 = 군인 팀(연두색 체력), 참가자 = 시민 팀(하늘색 체력)
- Windows 방화벽 창이 뜨면 '허용' (UDP 7777 포트 사용)
- PC 1대로 테스트: exe를 두 번 실행해서 하나는 방 만들기, 하나는 127.0.0.1로 참가
- 학교 와이파이에서 접속 안 되면 휴대폰 핫스팟에 두 PC 연결

[한 PC에서 2명 (오프라인)]
- '한 PC에서 2명' → 두 팀이 번갈아 한 PC로 플레이

[지도 (로비)]
- 접속하면(오프라인은 바로) 지도 화면으로 이동
- 초록 점 = 도전 가능한 지역. 클릭하면 그 지역에서 대전 (LAN에서는 방장이 고름)
- 군인이 이긴 지역은 빨강, 시민이 이긴 지역은 파랑으로 바뀜
- 수원, 대전, 광주, 부산 4곳이 다 끝나야 노량진이 열림
- 노량진에서 이긴 팀이 최종 승리

[조작]
A / D        이동
Space        점프
마우스       조준
좌클릭       공격 (수류탄·벽돌·야구방망이: 누르고 있다가 놓기)
1~4 / 휠    무기 선택
Q            갈고리 로프 끊기 / 콩콩이 내리기
W / S        로프 줄이기 / 늘리기 (로프 매달렸을 때)
Tab          같은 팀 다음 캐릭터 (공격 전)
F2           턴 넘기기
우클릭       그 자리 폭발 (테스트용)
Enter        게임 끝나고 지도로 (LAN에서는 방장, 6초 뒤 자동)
Esc          메뉴로 돌아가기
Alt + F4     종료

[무기]
군인: 수류탄(튕기다 3초 뒤 폭발), 총(3연발 관통, 뚫을수록 데미지 반감), 지뢰(앞에 설치, 다음 턴부터 작동), 갈고리 로프(한 판 3번)
시민: 야구방망이(꾹 눌러 풀스윙), 야전삽(긴 굴 파기), 벽돌(포물선 투척), 콩콩이(한 판 3번, 낙뎀 1/5)

[규칙]
턴 10초, 공격 1번 후 3초 후퇴
4칸 넘게 떨어지면 낙하 데미지, HP 0 또는 맵 아래로 떨어지면 사망
군인 4명 vs 시민 4명
상대 팀을 모두 쓰러뜨리면 승리
2턴째부터 낙하산 보급 상자가 떨어짐 (먹으면 체력 +30)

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
            PlayerSettings.runInBackground = true;
            PlayerSettings.forceSingleInstance = false;

            string exePath = Path.Combine(OutputFolder, ExeName);
            var options = new BuildPlayerOptions
            {
                scenes = File.Exists(MenuScenePath) && File.Exists(LobbyScenePath)
                    ? new[] { MenuScenePath, LobbyScenePath, ScenePath }
                    : new[] { ScenePath },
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
