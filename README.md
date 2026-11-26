# Noryangjin

**포트리스**의 각도·파워·바람 포격과 **웜즈**의 파괴 가능한 지형·이동을 합친 **2D 픽셀 턴제 포격 게임**입니다.

> 수행평가 프로젝트 · 개발 기간 1주 · 1인 개발
> 목표: **로컬 2인 플레이를 완성**하고, 시간이 남으면 **온라인 플레이(방장 + 참가 코드)**를 추가

---

## 1. 개발 환경

| 항목 | 내용 |
| --- | --- |
| 엔진 | Unity 6 (`6000.3.12f1`), 2D 프로젝트 |
| 렌더 | URP 2D (Renderer2D) |
| 입력 | Input System |
| 네트워크 | Netcode for GameObjects 2.10.0 (방장 모드) |
| 아트 | 픽셀아트 (Pixel Perfect Camera, Point 필터, 압축 없음) |

Unity Hub에서 **`Client/` 폴더**를 프로젝트로 열면 됩니다.

---

## 2. 게임 규칙

### 2.1 기본 흐름
- 2명(최대 4명)이 하나의 맵에서 **턴을 번갈아가며** 공격한다.
- 각 턴: **이동 → 무기 선택 → 조준(각도·파워) → 발사**
- 맵은 **작은 블록**으로 되어 있고, 폭발하면 **블록이 부서진다**.
- 맵 아래는 **물**이다. 빠지면 **즉사**한다.
- 마지막까지 살아남은 플레이어가 승리한다.

### 2.2 턴
```
행동 (15초: 이동·조준·공격 1번) → 공격하면 후퇴 (3초, 이동만)
   → 정리 (수류탄·넉백이 모두 멈출 때까지, 최대 6초) → 다음 팀 (그 팀의 다음 캐릭터)
   → 살아 있는 팀이 1개면 승리
```
- 시간 안에 공격하지 않으면 그냥 턴이 넘어간다. 턴 시간은 TurnManager에서 조절 (기본 15초)
- 구현: `Scripts/Core/TurnManager.cs`

### 2.3 캐릭터
- 팀마다 캐릭터 **3~5명** (기본 4명). 시작 위치는 랜덤, 팀이 섞여서 서고 가까이 붙을 수도 있음 (최소 4칸 간격)
- 한 번에 한 캐릭터만 조작. **Tab**으로 같은 팀 다음 캐릭터 선택 (머리 위 노란 화살표)
- 팀 차례가 오면 그 팀의 다음 캐릭터부터 시작 (웜즈 순서)
- HP 100, 머리 위에 팀 색으로 표시. 맞으면 데미지 숫자가 떠오름
- 맞으면 데미지 + **넉백** (날아가는 동안 조작 불가, 착지 후 미끄러지다 멈춤). 상대를 맵 밖으로 날리는 게 핵심 전략
- 사망: HP 0 (쓰러짐) 또는 **맵 아래로 추락** (즉사)

### 2.4 무기 (팀별 2종)

| 팀 | 무기 | 사용 방법 | 특징 |
| --- | --- | --- | --- |
| 군인 | 수류탄 | 좌클릭 누르고 있다 놓기 (파워) | 튕기다 3초 뒤 폭발, 지형 파괴 + 범위 데미지(최대 45) + 넉백 |
| 군인 | 총 | 좌클릭 | 3연발 직선 즉시 판정, 발당 10, 먼 거리용, 맞은 땅 조금 파임 |
| 시민 | 야구방망이 | 좌클릭 (근접) | 데미지 25, **넉백 매우 큼** (날려서 맵 밖으로) |
| 시민 | 야전삽 | 좌클릭 (근접) | 데미지 15, 넉백 작음, **앞쪽 땅을 팜** |

무기 수치는 `ScriptableObjects/Weapons/*.asset` (WeaponData)에서 조절한다.

### 2.4.1 조작

| 키 | 동작 |
| --- | --- |
| `A` / `D` | 이동 |
| `Space` | 점프 |
| 마우스 | 조준 |
| 좌클릭 | 공격 (수류탄은 누르고 있다 놓기, 최대 파워면 자동 투척) |
| `1` / `2` / 휠 | 무기 선택 |
| `Tab` | 같은 팀 다음 캐릭터 (공격 전) |
| `F2` | 턴 바로 넘기기 (테스트용) |
| 우클릭 | 그 자리 폭발 (테스트용, `Terrain`의 DebugExplodeOnClick 끄면 비활성) |
| `R` | 게임 종료 후 다시 하기 |

### 2.5 지형 블록

| 블록 | 설명 |
| --- | --- |
| 아스팔트 윗면 (`ground_top`) | 배경 땅의 갈색 경계선 + 회색. 폭발로 새로 드러난 윗면도 이 타일로 바뀜 |
| 아스팔트 (`ground`) | 땅 속. 폭발하면 부서짐 |

### 2.6 스테이지
- 도시 배경 4종: 노량진, 부산, 대전, 수원. 하늘·건물 부분을 2배 크기로 카메라 뒤에 고정
- 화면 480×270 (가로 60칸), 맵 **180칸 × 약 34칸** (화면 3개 너비) → 멀리 있는 상대를 포물선으로 맞춤
- 지형: 양쪽 시작 자리가 낮고 가운데 언덕 + 랜덤 굴곡 (**분할 정복: 중점 변위법**). 블록은 배경 땅과 같은 아스팔트
- 맵 아래(y < 0)나 양옆 밖으로 떨어지면 사망

### 2.7 캐릭터
- 군인(Soldier), 시민(Citizen). 24×24 px 프레임 8개 시트
- 애니메이션: Idle(0~1), Walk(2~5), Hurt(6), Dead(7)

---

## 3. 구현 방식

### 3.1 지형: Tilemap + Unity 물리
- 맵은 **Tilemap**에 블록 타일을 칠해서 만든다. 블록 1칸 = 8×8px.
- 충돌: `TilemapCollider2D` + `CompositeCollider2D` (Unity가 블록 외곽선을 하나로 합쳐줌)
- 폭발: 반경 안의 칸을 `SetTiles(..., null)`로 한 번에 지움 → 콜라이더는 Unity가 자동으로 갱신
- 캐릭터와 탄은 `Rigidbody2D`로 움직인다.
- 물: 맵 아래 일정 높이(`WaterLevel`)보다 내려가면 사망

### 3.2 온라인 (시간이 남으면)
- **방장 모드**: 방을 만든 PC가 서버 역할을 하고, 판정(턴, 데미지, 사망)을 맡는다.
- 접속: 같은 네트워크면 IP 입력, 다른 네트워크면 Unity Relay 참가 코드
- 동기화

| 대상 | 방식 |
| --- | --- |
| 턴 정보, 타이머, 바람 | `NetworkVariable` (TurnManager) |
| 캐릭터 위치 | `NetworkTransform` |
| HP | `NetworkVariable` |
| 발사 | 클라이언트 → 서버 `FireServerRpc(무기, 각도, 파워)` |
| 지형 파괴 | 서버 → 전원 `ExplosionClientRpc(위치, 반경)` |

- 로컬 2인 모드도 **"내 PC에서 방장 모드로 실행"**하는 방식으로 만들어서, 온라인을 붙일 때 코드를 다시 짜지 않게 한다.

---

## 3.3 사용한 알고리즘 (코드 위치)

| 기능 | 알고리즘 | 파일 → 함수 | 시간 복잡도 | 참고 문제 |
| --- | --- | --- | --- | --- |
| 지형 생성 | 분할 정복 (중점 변위법) + 기본 언덕 모양 | `Scripts/Editor/StageBuilder.cs` → `GenerateHeights()`, `Displace()` | O(W) | – |
| 떠 있는 땅 무너뜨리기 | 멀티 소스 BFS (맨 아랫줄 = 시작점) | `Scripts/Terrain/TerrainManager.cs` → `Explode()`, `RemoveFloatingChunks()` | O(W×H) | 백준 2636 치즈 |
| 시작 위치 배치 (기본, 웜즈 방식) | 랜덤 셔플(Fisher–Yates) + 그리디 (최소 간격 보장) | `Scripts/Terrain/SpawnPlanner.cs` → `FindCandidates()`, `PlaceRandom()` / 호출: `Scripts/Core/SpawnManager.cs` → `ComputePositions()` | O(W×H + N×K) | – |
| 시작 위치 배치 (비교용, 포트리스 방식) | 이분 탐색 + 그리디 (최소 간격 최대화) | `SpawnPlanner.cs` → `Place()`, `Greedy()` / SpawnManager Mode = `MaxSpread` | O(W×H + N log W) | 백준 2110 공유기 설치 |
| 팀 / 캐릭터 순서 | 원형 순회 (팀마다 다음 캐릭터) | `Scripts/Core/TeamManager.cs` → `NextCharacter()`, `NextTeam()` | O(K) | – |
| 1칸 턱 오르기 | 직접 만든 규칙 (앞쪽 아래 막힘 + 위쪽 빈 공간) | `Scripts/Character/CharacterMovement.cs` → `TryStepUp()` | O(1) | – |

---

## 4. 폴더 구조

```
Noryangjin/
├── Client/                     # Unity 프로젝트
│   └── Assets/_Project/
│       ├── Art/                # Sprites, Animations, Materials, Shaders, VFX, Fonts
│       ├── Audio/              # BGM, SFX
│       ├── Prefabs/            # Characters, Projectiles, UI, VFX, Network
│       ├── Scenes/             # Menu, Game
│       ├── ScriptableObjects/  # Weapons, GameRules
│       ├── Scripts/
│       │   ├── Core/           # GameManager, TurnManager, 카메라, 물
│       │   ├── Terrain/        # TerrainManager (Tilemap 파괴)
│       │   ├── Character/      # 이동, 조준, HP
│       │   ├── Weapon/         # 무기, 탄, 폭발
│       │   ├── Network/        # 접속(방장/참가), RPC
│       │   ├── UI/             # 메뉴, HUD, 결과 화면
│       │   └── Editor/         # 에디터 도구
│       └── Settings/
├── Docs/                       # 단계별 가이드 (Guide-01, 02, ...)
├── README.md
└── TODO.md
```

> 빈 폴더 유지를 위해 `.gitkeep`이 들어 있습니다. Unity는 `.`으로 시작하는 파일을 무시합니다.

---

## 5. 코딩 규칙

- 네임스페이스: `Noryangjin.<폴더명>` (예: `Noryangjin.Terrain`)
- 클래스/메서드: `PascalCase`, private 필드: `_camelCase`, 인스펙터 노출은 `[SerializeField] private`
- 밸런스 수치는 코드에 쓰지 않고 ScriptableObject로
- 판정(턴 전환, 데미지, 사망)은 서버(방장)에서만: `IsServer` 확인

---

## 6. 일정

자세한 체크리스트는 [TODO.md](TODO.md)

| 일차 | 목표 |
| --- | --- |
| 1 | 프로젝트 세팅, 매니저 뼈대, 블록 지형 + 폭발 파괴 |
| 2 | 캐릭터 이동/점프, 물 즉사, 조준·파워, 바주카 |
| 3 | 턴 시스템, 바람, HP·넉백·승패 판정 → **로컬 2인 플레이 완성** |
| 4 | HUD, 메뉴·결과 화면, 수류탄·샷건 |
| 5 | 온라인: 방장/참가, 턴·발사·폭발 동기화 |
| 6 | 온라인 버그 수정, 효과음·이펙트, 맵 다듬기 |
| 7 | 빌드, 학교 네트워크 테스트, 발표 준비 (예비일) |

> **4일차까지 로컬 2인 플레이가 완성되지 않으면 온라인은 포기하고 완성도에 집중합니다.**
