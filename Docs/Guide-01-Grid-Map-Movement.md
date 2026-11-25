# 가이드 01 — 사각 격자 · 맵 · 캐릭터 이동

**목표**: 블록으로 된 맵 위를 캐릭터가 걷고, 점프하고, 1칸 턱을 넘어가며, 카메라가 따라온다.
**예상 시간**: 2~3시간

---

## 0. 기준 단위 (꼭 기억)

| 항목 | 값 | 의미 |
| --- | --- | --- |
| 블록 1칸 | **8×8 px** | 지형 타일 하나 |
| PPU (Pixels Per Unit) | **8** | 블록 1칸 = Unity 1유닛 → 좌표 1 = 1칸 |
| 캐릭터 | **24×24 px** 프레임 (몸통 약 12×22 px) | 약 가로 1.5칸 × 세로 3칸 |
| 화면 기준 해상도 | **480×270** | 화면에 가로 60칸 × 세로 33.75칸 |
| 맵 | **180칸 × 약 34칸** | 화면 3개 너비, 카메라가 가로로 따라감 |
| 배경 | 240×95 (하늘·건물만), **2배 크기** (PPU 4) | 카메라 뒤에 고정, 길바닥 = 골짜기 높이(10칸) |
| 지형 높이 | 10 ~ 22칸 | 양쪽 시작 자리 낮고 가운데 언덕 |

모든 숫자는 이 기준에 맞춘다. 좌표 `(10, 5)`는 "왼쪽에서 10칸, 위로 5칸"이다.

---

## ⚡ 빠른 방법 (메뉴 3번)

아래 2~9단계를 메뉴가 대신 해준다. 직접 해보고 싶으면 2단계부터 따라가면 된다.

1. `File > New Scene` → **`Lit 2D (URP)`** → `Assets/_Project/Scenes/Game` 으로 저장
2. **`Noryangjin > 캐릭터 시트 → 애니메이션 + 프리팹`**
   - `soldier.png`, `citizen.png`(24×24 프레임 8개)를 잘라서 애니메이션과 프리팹을 만든다
   - 프레임 배치: `0~1` Idle, `2~5` Walk, `6` Hurt, `7` Dead
   - 결과: `Art/Animations/Soldier|Citizen/`, `Prefabs/Characters/Soldier|Citizen.prefab`
3. **`Noryangjin > 스테이지 만들기 > 노량진`** (부산/대전/수원도 있음)
   - 가로 180칸 맵에 **언덕·골짜기 지형**(배경 땅과 같은 아스팔트 블록)을 칠한다. 같은 도시는 항상 같은 지형
   - 배경(하늘·건물)을 2배 크기로 카메라 뒤에 붙이고, 배경 길바닥을 골짜기 높이에 맞춘다
   - Grid/Terrain이 없으면 충돌 설정까지 해서 만들고, 카메라를 480×270 + 가로 따라가기로 설정한다
   - 씬에 캐릭터가 없으면 Soldier(왼쪽 끝, 조작 가능)와 Citizen(오른쪽 끝, 조작 꺼짐)을 세운다. 있으면 자리만 옮긴다
   - 다시 누르면 지형이 처음 상태로 돌아간다. `Ctrl + Z`로 취소 가능
4. `Ctrl + S` 저장 → ▶ Play
   - `A`/`D` 이동(Walk 애니메이션), 멈추면 Idle, `Space` 점프
   - **마우스 오른쪽 클릭**: 그 자리 폭파 → 땅이 파이고, 새로 드러난 윗면에 갈색 경계선이 생김

---

## 1. 미리 준비된 것

| 파일 | 내용 |
| --- | --- |
| `Art/Sprites/Terrain/ground_top.png`, `ground.png` | 배경 땅과 같은 색의 블록 (윗면 / 속) |
| `Art/Sprites/Backgrounds/*.png` | 도시 배경 4장 (240×135) |
| `Art/Sprites/Characters/soldier.png`, `citizen.png` | 캐릭터 시트 (24×24 × 8프레임) |
| `Scripts/Character/CharacterAnimator.cs` | 이동 상태 → Idle/Walk 애니메이션, 피격·사망 모션 |
| `Scripts/Terrain/TerrainManager.cs` | 폭발 시 블록 삭제 + 윗면 경계선 갱신 |
| `Scripts/Editor/CharacterSheetSetup.cs` | 캐릭터 시트 자르기 + 애니메이션 + 프리팹 메뉴 |
| `Scripts/Editor/StageBuilder.cs` | 배경에 맞춘 스테이지 생성 메뉴 |
| `Scripts/Editor/PixelArtImporter.cs` | `Art/Sprites`에 넣는 이미지에 픽셀아트 설정 자동 적용 |
| `Scripts/Character/CharacterMovement.cs` | 이동, 점프, 1칸 턱 오르기 |
| `Scripts/Core/CameraFollow.cs` | 카메라가 캐릭터 따라가기 |
| `Scripts/Editor/TerrainTileSetup.cs` | 메뉴 한 번으로 타일 파일 생성 + 팔레트에 넣기 |

> 경로는 모두 `Assets/_Project/` 기준.

### ✅ 확인: 이미지 설정이 자동으로 됐는지
1. Project 창에서 `Art/Sprites/Terrain/dirt.png` 클릭
2. Inspector에서 확인
   - Texture Type: `Sprite (2D and UI)`
   - Pixels Per Unit: `8`
   - Filter Mode: `Point (no filter)`
   - Compression: `None`
3. 다르면 → 이미지 우클릭 > **Reimport**. 그래도 다르면 직접 위 값으로 바꾸고 Apply.

> 앞으로 새 그림도 `Art/Sprites/` 아래에 넣기만 하면 같은 설정이 자동으로 적용된다.
> `Characters` 폴더 이미지는 기준점이 **발밑**으로 잡힌다 (캐릭터 위치 = 발 위치).

---

## 2. Game 씬 만들기

1. `File > New Scene` → **`Lit 2D (URP)`** 선택 → **Create**
   - 목록에 Basic(3D)만 보이면 프로젝트를 잘못 연 것 → Unity Hub에서 `Client` 폴더를 열었는지 확인
2. `Ctrl + S` → `Assets/_Project/Scenes/` 에 **`Game`** 이름으로 저장
3. `File > Build Profiles` → **Scene List**에 `Game` 추가 (Add Open Scenes)
4. Scene 창 위쪽 툴바의 **`2D` 버튼이 켜져 있는지** 확인

---

## 3. 카메라 (픽셀아트용)

`Main Camera` 선택 후:

1. **Add Component → `Pixel Perfect Camera`**
   - Assets Pixels Per Unit: **`8`**
   - Reference Resolution: **`480` × `270`**
   - Grid Snapping: **`Pixel Snapping`**
   - Crop Frame: `None`
2. Camera 컴포넌트 → Environment
   - Background Type: `Solid Color`
   - Background: 하늘색 (예: `#87CEEB`)

> Pixel Perfect Camera가 있으면 카메라 크기(Size)는 자동으로 정해진다. 직접 바꾸지 않는다.

---

## 4. 사각 격자(Grid) + Tilemap

1. Hierarchy 빈 곳 우클릭 → **`2D Object > Tilemap > Rectangular`**
   - `Grid` 오브젝트와 그 아래 `Tilemap`이 생긴다
2. `Grid` 선택 → **Cell Size가 `1, 1, 0`** 인지 확인 (블록 1칸 = 1유닛)
3. `Tilemap` 이름을 **`Terrain`** 으로 변경

---

## 5. 타일 팔레트 만들기

1. **`Window > 2D > Tile Palette`** 열기
2. 팔레트 이름 드롭다운 → **Create New Palette**
   - Name: `Terrain`, Grid: `Rectangular`, Cell Size: `Automatic`
   - 저장 위치: **`Assets/_Project/Art/Tiles`**
3. Unity 상단 메뉴 **`Noryangjin > Terrain 타일 + 팔레트 갱신`** 클릭
   - `Art/Sprites/Terrain/`의 이미지마다 타일 파일(`Art/Tiles/*.asset`)이 만들어지고 팔레트에 들어간다
   - 타일 그림을 추가하거나 바꾼 뒤에도 이 메뉴만 다시 누르면 된다

> 이미지를 Tile Palette 창에 직접 드래그하는 방법도 있지만, 안 올라가는 경우가 있어서 메뉴를 쓴다.

---

## 6. 맵 칠하기

Tile Palette 창 위쪽 **Active Tilemap이 `Terrain`** 인지 확인하고 칠한다.

| 단축키 | 도구 |
| --- | --- |
| `B` | 붓 (한 칸씩) |
| `U` | 사각형 채우기 (드래그로 넓게) |
| `D` | 지우개 (Shift + 클릭으로도 지움) |
| `I` | 스포이드 (칠해진 타일 집기) |
| `G` | 영역 채우기 |

### 맵 만들기 규칙
- 크기: 가로 약 **0 ~ 100칸**, 세로 약 **0 ~ 30칸**
- 맵 **아래와 양옆은 비워둔다** → 나중에 물이 들어갈 자리 (떨어지면 죽음)
- 섬(땅덩어리) 3~4개, 섬 사이는 점프로 건너기 어려운 간격
- 맨 윗줄은 `grass`, 그 아래는 `dirt`
- `bedrock`(안 부서지는 블록)은 섬 가운데 기둥처럼 조금만
- 양쪽 끝 섬에 **캐릭터가 설 평평한 자리**를 만든다
- 1칸 턱, 2칸 턱, 3칸 벽을 일부러 섞어서 이동 테스트를 할 수 있게

```
예시 (■ 땅, ▓ 기반암, 공백 = 하늘/물)

        ■■■                          ■■■■
  ■■■■■■■■■■■■         ■■■        ■■■■■■■■■■■
  ■■■■■▓■■■■■■■     ■■■■■■■■     ■■■■■▓■■■■■■
   ■■■■▓■■■■■■       ■■▓■■■       ■■■■▓■■■■■
     ■■▓■■■           ■▓■■          ■■▓■■■
```

---

## 7. 지형 충돌

`Terrain` 선택 후:

1. **Add Component → `Tilemap Collider 2D`**
   - Composite Operation: **`Merge`**
2. **Add Component → `Composite Collider 2D`**
   - `Rigidbody 2D`가 같이 붙는다 → Body Type: **`Static`**
   - Composite Collider 2D의 Geometry Type: **`Polygons`**
3. Scene 창에서 땅 외곽선을 따라 **초록색 선**이 보이면 성공

> 칸마다 콜라이더가 따로 있으면 캐릭터가 칸 경계에 걸린다. Composite가 하나로 합쳐준다.

---

## 8. 캐릭터

1. Project 창의 `player_blue.png`를 **Hierarchy로 드래그** → 이름을 **`Player1`** 로 변경
2. Position을 왼쪽 섬 평평한 자리 **바로 위**로 (예: `X 5, Y 15, Z 0`)
3. Sprite Renderer → Order in Layer: **`10`** (지형보다 앞에 보이게)
4. **Add Component → `Character Movement`**
   - `Rigidbody 2D`와 `Capsule Collider 2D`가 자동으로 붙고, 콜라이더 크기도 그림에 맞춰진다
5. Rigidbody 2D → Gravity Scale: **`3`** (점프가 둥실거리지 않게)
6. Scene 창에서 초록색 캡슐이 캐릭터를 감싸는지 확인

### Character Movement 값

| 값 | 기본 | 설명 |
| --- | --- | --- |
| Move Speed | 5 | 초당 이동 칸 수 |
| Jump Speed | 11 | Gravity Scale 3 기준 약 2칸 높이 점프 |
| Air Control | 20 | 공중 좌우 조작 정도 (0 = 공중 조작 없음) |
| Step Height | 1.05 | 자동으로 올라가는 턱 높이 (1칸) |
| Accept Input | ✔ | 끄면 조작 안 됨 (나중에 턴 시스템이 사용) |

> 캐릭터를 선택하면 Scene 창에 **노란 상자**(턱 검사 영역)가 보인다.

### 2번째 캐릭터 (지금은 조작 안 함)
1. `Player1` 선택 → `Ctrl + D` 복제 → 이름 **`Player2`**
2. Sprite를 `player_red`로 바꾸고, 오른쪽 섬 위로 이동
3. Character Movement → **Accept Input 체크 해제** (안 그러면 둘이 같이 움직임)

---

## 9. 카메라가 따라오게

1. `Main Camera` 선택 → **Add Component → `Camera Follow`**
2. Target에 **`Player1`** 드래그
3. (선택) Clamp To Bounds 체크 → Bounds를 맵 크기에 맞게 (예: `X -10, Y -10, W 120, H 50`)
   - 카메라를 선택하면 Scene 창에 하늘색 사각형으로 보인다

---

## 10. 테스트 ▶

Play 버튼을 누르고 확인:

- [ ] `A`/`D` (또는 ←/→)로 좌우 이동, 키를 떼면 바로 멈춤
- [ ] `Space`로 점프, 약 2칸 높이
- [ ] **1칸 턱**은 걸어서 자동으로 올라감
- [ ] **2칸 턱**은 점프해야 올라감
- [ ] 벽에 붙어서 점프해도 벽에 달라붙지 않음
- [ ] 왼쪽으로 가면 캐릭터가 왼쪽을 봄
- [ ] 섬 끝에서 떨어지면 계속 떨어짐 (물은 다음 가이드)
- [ ] 카메라가 부드럽게 따라옴
- [ ] `Player2`는 움직이지 않음

모두 되면 **`Ctrl + S`로 씬 저장 후 git 커밋**.

---

## 11. 문제 해결

| 증상 | 원인 / 해결 |
| --- | --- |
| Tile Palette에 이미지를 드래그해도 안 올라감 | `Noryangjin > Terrain 타일 + 팔레트 갱신` 메뉴 사용 |
| 상단에 `Noryangjin` 메뉴가 없음 | 스크립트 컴파일 전이거나 에러가 있음 → Console 창 확인 |
| 팔레트에 타일이 있는데 안 칠해짐 | Tile Palette 창 위쪽 Active Tilemap이 `Terrain`인지, 붓(`B`)이 선택됐는지 |
| 캐릭터가 땅을 뚫고 떨어짐 | `Terrain`에 Tilemap Collider 2D + Composite Collider 2D가 있는지, Composite Operation이 `Merge`인지 |
| 캐릭터가 데굴데굴 구름 | Rigidbody 2D → Constraints → Freeze Rotation Z (코드에서도 고정하지만 확인) |
| 평지에서 칸 경계마다 걸림 | Composite Collider 2D가 없거나 Geometry Type이 `Outlines`로 되어 있음 → `Polygons` |
| 1칸 턱을 못 올라감 | 캐릭터 콜라이더가 너무 넓거나 Step Height가 1보다 작음 → 1.05 확인 |
| 점프가 너무 낮음/높음 | Jump Speed 또는 Gravity Scale 조정 |
| 타일 사이에 가는 줄이 보임 | Pixel Perfect Camera 확인, 이미지 Filter Mode가 `Point`인지 |
| 그림이 흐릿함 | 이미지 Filter Mode `Point`, Compression `None` |
| 캐릭터가 지형 뒤에 숨음 | Sprite Renderer → Order in Layer를 지형보다 크게 |
| 키를 눌러도 안 움직임 | Accept Input 체크 확인, Console 창에 에러가 있는지 확인 |
| `Player/Move` 를 못 찾는다는 에러 | `Edit > Project Settings > Input System Package` → Project-wide Actions에 `InputSystem_Actions`가 지정돼 있는지 |

---

## 다음 가이드

**02 — 물 · 지형 파괴**: 물에 빠지면 사망, 클릭한 곳 블록 폭파
