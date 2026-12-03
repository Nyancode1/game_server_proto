P90 / CURVEBALL — 1대1 피구 멀티플레이 프로토타입

실행 환경
- Unity 6000.3.22f1, Windows 클라이언트
- C# 전용 서버는 .NET 10을 사용하며, Windows 배포본의 Server 폴더에 런타임을 함께 포함합니다. 방을 만들거나 참가하는 PC에는 .NET을 별도로 설치하지 않아도 됩니다.
- Unity에서 Windows 빌드를 만드는 개발 PC에는 .NET 10 SDK가 필요합니다. 빌드 과정에서 C# 서버도 자동으로 빌드합니다.
- System.Net.Sockets를 직접 사용합니다. NGO, Mirror, Photon 등 네트워크 프레임워크는 사용하지 않습니다.

같은 와이파이 / LAN에서 방 만들고 참가하기
1. 두 PC에서 빌드된 게임을 실행합니다. 실행 파일 이름은 달라도 됩니다.
   전체화면/창모드는 Alt+Enter로 전환합니다. 이 PC에 창모드가 저장되어 있다면 Play-Fullscreen.cmd로 전체화면 실행할 수 있습니다.
2. 방장은 PLAYER NAME을 입력하고 CREATE ROOM을 누릅니다. 서버가 자동으로 열립니다.
3. 상대는 오른쪽 NEARBY ROOMS에서 방장 이름의 방을 찾아 JOIN을 누릅니다.
   방은 1초마다 자동으로 검색합니다. FIND ROOMS / REFRESH로 바로 다시 찾을 수도 있습니다.
4. 두 사람이 들어오면 자동으로 경기가 시작됩니다. IP나 포트 입력은 필요하지 않습니다.
5. ESC > CLOSE ROOM을 누르거나 방장 게임을 종료하면 해당 방의 서버도 종료됩니다.
   참가자가 LEAVE ROOM을 누르면 방은 유지되고 방장은 다른 참가자를 기다립니다.
6. Windows 방화벽이 묻는 경우 게임과 Dodgeball.Server를 사설 네트워크에서 허용하세요.
   방 검색은 UDP 47777, 게임 통신은 자동으로 선택한 TCP 포트를 사용합니다.
7. 같은 공유기의 유선과 와이파이 사이에서도 사용할 수 있습니다. 게스트 와이파이/기기 격리 기능이 켜진 네트워크에서는 검색이나 접속이 막힐 수 있습니다.
   검색만 막힌 경우 DIRECT IP / ADVANCED에서 수동 접속할 수 있습니다.
8. 한 PC에서는 LAN 방 하나를 호스팅합니다. 가득 찬 방은 2/2로 표시되고 JOIN이 비활성화됩니다.
   닫힌 방은 목록에서 약 4초 이내에 사라집니다.

바로 플레이하기 (한 PC, 2개 클라이언트 / 기존 테스트 런처)
1. 이 프로젝트 폴더의 Play-Local.cmd를 더블클릭합니다.
2. PowerShell 스크립트 실행 정책을 변경할 필요가 없습니다.
3. 서버와 게임 창 두 개가 실행되고, 둘 다 접속하면 자동으로 경기가 시작됩니다.
4. Alt+Tab으로 게임 창을 전환합니다. ESC는 마우스 잠금을 풀고 접속 메뉴를 엽니다.
5. 두 게임 창을 닫으면 런처가 자신이 시작한 서버도 종료합니다.
   개발용 Play-Local.ps1도 제공하지만, PowerShell 스크립트 실행이 허용된 환경에서만 사용할 수 있습니다.

Unity 에디터에서 플레이하기
1. Assets/DodgeballPrototype/Scenes/P90Arena.unity를 엽니다. P90 > Create or Open Arena 메뉴도 가능합니다.
2. Play를 누릅니다.
3. CREATE ROOM은 별도의 C# 서버 프로세스를 시작하고 로컬 플레이어를 접속시킵니다.
4. ESC > OPEN SECOND CLIENT는 빌드된 실행 파일을 실행해 두 번째 플레이어를 접속시킵니다.
5. 다른 PC의 게임에서는 방 목록의 JOIN으로 접속합니다. DIRECT IP / ADVANCED의 JOIN SERVER는 수동 주소 접속입니다.

수동 주소로 접속하기 (별도 서버를 직접 실행하는 경우)
1. 서버 PC에서 Start-Server.cmd를 실행합니다. 서버 콘솔에서 Ctrl+C를 누르면 종료됩니다.
   소스 수정 후 서버만 재빌드할 때는 Server/start-server.ps1 또는 아래 재빌드 명령을 사용하세요.
2. 서버 PC의 게임은 127.0.0.1, 다른 PC의 게임은 서버 PC의 LAN IPv4 주소로 JOIN SERVER 합니다.
3. 기본 포트는 TCP 7777입니다. Windows 방화벽에 접근 허용 요청이 나오면 테스트할 사설 네트워크 범위에 맞춰 허용합니다.
4. 같은 LAN 밖에서 접속하려면 접근 가능한 서버 주소와 네트워크 설정이 필요합니다. 공인 서버 배포/라우터 포트포워딩은 자동 수행하지 않습니다.
5. 다른 PC에는 게임의 빌드 폴더 전체를 복사하세요. Server 폴더도 함께 전달해야 하며, 방장과 참가자 모두 .NET Runtime 설치가 필요하지 않습니다.

조작
- WASD: 카메라 기준 이동
- 마우스: 3인칭 시점 회전
- 상체는 시점 방향을, 골반과 다리는 이동 방향에 맞는 각도를 향합니다. S는 뒷걸음입니다.
- 대각 전진과 대각 후진은 서로 다른 골반 비틀림을 사용합니다. 정지 중 작은 시점 회전에는 발을 유지하고,
  상하체 각도 차이가 55도를 넘으면 발을 옮기며 골반이 따라옵니다.
- 이동 중에도 차징/투척할 수 있습니다. 하체 이동과 상체 투척 애니메이션을 분리했습니다.
- Space: 점프 (계단은 이동만 해도 올라갑니다)
- Left Shift: 이동 방향으로 몸 전체를 구르는 회피. 정지 중에는 바라보는 방향으로 구릅니다.
- 마우스 왼쪽 누르기: 차징 / 놓기: 투척
- F: 페이크 동작. 공은 유지되며 보유 제한 시간은 계속 흐릅니다.
- 마우스 오른쪽 또는 E: 잡기
- ESC: 메뉴와 마우스 잠금 전환. 온라인 경기는 일시정지되지 않습니다.

구현한 규칙
- 1대1. 각 라운드 체력 2, 2라운드 선승. 경기 종료 후 자동 재경기.
- 공 한 개가 여러 지정 지점 중 무작위로 생성됩니다. 가까이 접근하면 자동으로 줍습니다.
- 공을 얻은 뒤 10초 내에 던져야 합니다. 초과하면 폭발 효과와 함께 손에서 사라지고 자신에게 1 피해를 줍니다.
  2초 후 무작위 생성 지점에 새 공이 나타납니다. 대기 중에는 다시 주울 수 없습니다.
  말로 설명한 '획득 후 제한 시간'을 우선 적용했고, 10초 수치는 PPT에서 가져왔습니다.
- 던질 때 화면에 들어오고 엄폐물에 가리지 않은 상대를 자동으로 선택합니다.
- 처음에는 시선 방향으로 출발하고, 상대에게 이어지는 곡선 경로를 따라 휘어집니다.
  같은 발사 위치와 타깃이면 차징 강도와 무관하게 같은 곡선을 사용하며 이동 속도만 달라집니다.
- 투척 시 타깃이 없으면 중력 14m/s²와 공기저항 0.55/s를 받아 감속하며 포물선으로 떨어집니다.
  유도 중 화면 밖으로 나가도 기존 타깃은 유지됩니다.
- 벽을 우회하지 않습니다. 벽에 부딪히면 공격/유도가 끝나고 공이 떨어져 다시 주울 수 있습니다.
- 차징은 공 속도를 14~28m/s로 변경합니다. 최대 차지 시간 1.1초.
- 잡기 판정은 0.28초. E 또는 오른쪽 마우스를 누르는 순간 공을 정면 45도 이내로 바라봐야 합니다.
  공이 자신에게 날아오는 중이어야 하며, 실제 접촉 순간에도 방향 조건을 만족해야 잡힙니다.
  실패 경직은 0.35초이며, 잡기 입력부터 재사용까지 0.85초입니다.
- 잡기에 성공하면 소유권이 바뀌고 1초간 풀차지 역습 보너스를 받습니다.
- 구르기는 0.4초, 속도 20m/s, 재사용 대기는 1.3초. 시작한 방향을 유지하며 약 8m 이동합니다.
  구르는 동안 속도 궤적 3줄과 바닥 입자가 표시됩니다.
  무적 대신 실제 이동으로 피하는 방식이며, 공을 들고 있어도 전신 구르기 동작을 사용합니다.
- 60초 후에는 폭탄 공 표시로 전환됩니다. 보유 제한 피해는 시작부터 적용합니다.
- 벽, 엄폐물, 점프 가능한 발판, 자동으로 올라가는 계단을 포함합니다.
- 맵은 외벽 중심 기준 44 x 44m입니다. 남북 전망대와 계단, 낮은 바리케이드, 높은 기둥,
  ㄱ자 엄폐물, 점프용 블록을 추가했습니다. 공 생성 지점은 지상/고지대에 총 9곳입니다.
- 공 지름은 0.7m이며 서버 충돌 반지름도 0.35m로 일치합니다. 비행 중 부드러운 이중 궤적과
  작은 입자가 나타나며, 벽에 맞아 떨어질 때 충돌 입자가 발생합니다.

캐릭터와 Blender 원본
- 현재 원본: ArtSource/Blender/P90Mannequin.blend. 흰색 로우폴리 인간형입니다.
- 이전 여우와 로봇 원본은 보존하며 현재 게임에서는 사용하지 않습니다.
- P90_Mannequin_Studio 씬의 P90MannequinRig와 Mannequin_Character가 현재 게임용 모델입니다.
  조명, 카메라, 바닥은 미리보기용이며 Unity로 내보내지 않습니다.
- P90MannequinRig의 Action Editor에서 Mannequin_ 접두사 액션을 선택합니다. 30fps 기준입니다.
  Idle / Run / Throw / Roll, 정확히 4개 클립을 사용합니다.
- 각 액션의 프레임 범위는 ArtSource/Blender/P90Mannequin-actions.json에 기록되어 있습니다.
- 재현용 제작 스크립트: ArtSource/Blender/build_p90_mannequin.py. 해당 씬이 없는 파일에서 처음 생성하는 용도입니다.
  수동 수정한 원본 위에서 재실행하지 마세요. 이미 P90_Mannequin_Studio가 있으면 중단합니다.
- Unity 모델: Assets/DodgeballPrototype/Art/P90Mannequin.fbx
- Unity 프리팹: Assets/DodgeballPrototype/Resources/P90Player.prefab
- 모델과 리그를 FBX로 다시 내보낸 뒤 P90 > Import Player Art and Animations를 실행하면 됩니다.
  FBX는 선택한 리그/메시만, 모든 액션 Bake, Add Leaf Bones 끄기, -Z Forward / Y Up 설정입니다.
- Animator 기본 레이어는 Idle/Run 혼합과 Roll, Upper Body 레이어는 Spine 위쪽에 Throw를 재생합니다.
  뒷걸음은 같은 Run 클립을 역재생합니다. 차징/페이크는 Throw의 준비 자세를 재사용합니다.
  Root Motion은 끄고, 실제 이동과 투척 판정은 C# 서버가 담당합니다.
- 전진 9m/s, 옆걸음 8m/s, 뒷걸음 6.8m/s입니다. 차징 중에는 최대 7.5m/s입니다.
- P90 > Validate Player Animation Layers에서 4개 클립과 이동 중 투척의 하체 보존을 검사합니다.
- 서버 위치 보정은 표시 위치의 오프셋으로 흡수합니다. 점프 중 서버 높이와 클라이언트 중력을 동시에 섞지 않습니다.
  카메라는 높이를 부드럽게 추적해 계단 높이 변화와 점프/착지 충격을 완화하며 마우스 회전은 즉시 반영합니다.

구조
- Assets/DodgeballPrototype/Shared: 전송 데이터, 프레임 규약, 공통 맵, 서버 게임 시뮬레이션
- Assets/DodgeballPrototype/Runtime: 소켓 클라이언트, 3인칭 조작, 화면 보간/예측, 모델과 HUD
- Assets/DodgeballPrototype/Editor: 씬 생성 및 Windows 클라이언트 빌드 메뉴
- Server: 별도로 실행되는 콘솔 서버와 검증 코드. Shared 코드를 링크해 사용합니다.
- 서버 60Hz, 상태 전송 20Hz, 클라이언트 입력 전송 약 30Hz
- TCP 메시지: 4바이트 little-endian 길이 + UTF-8 JSON. 부분 수신과 여러 메시지 연속 수신을 처리합니다.
- 서버가 이동, 공 소유권, 궤적, 충돌, 잡기, 피격, 타이머, 라운드를 결정합니다.
- 클라이언트의 이동 표시에는 단순 예측/위치 보정, 상대 표시에는 보간을 사용합니다.

재빌드
1. Unity의 기본 Scene List에 P90Arena가 첫 시작 씬으로 등록되어 있습니다. SampleScene은 빌드 대상에서 제외했습니다.
2. File > Build Profiles에서 Windows를 선택한 뒤 Build 또는 Build And Run을 사용해도 됩니다.
   별도 Build Profile에서 Scene List를 재정의한다면 P90Arena를 첫 씬으로 포함하세요.
3. 빌드할 때 C# 서버를 Windows x64 self-contained 방식으로 publish하고, 런타임을 포함한 전체 결과물을 실행 파일 옆의 Server 폴더에 넣습니다.
   배포 설정: Server/Properties/PublishProfiles/WindowsStandalone.pubxml. 최초 publish 시 개발 PC에서 런타임 패키지를 내려받습니다.
4. 빌드된 게임을 실행하고 CREATE ROOM을 누르면 동봉된 서버로 방을 만듭니다.
   OPEN SECOND CLIENT는 실행 파일 이름에 관계없이 같은 게임을 하나 더 실행합니다.
5. P90 > Build Windows Client 메뉴도 사용할 수 있습니다. 이 메뉴의 출력 위치는 Builds/Dodgeball입니다.
6. 다른 PC에 전달할 때는 실행 파일 하나가 아니라 빌드 출력 폴더 전체를 전달하세요.
   실행 중인 서버를 종료하고 재빌드하세요. Windows에서는 실행 중인 DLL이 잠길 수 있습니다.
   서버만 재빌드하려면 dotnet build Server/Dodgeball.Server.csproj -c Release를 사용합니다.
   다른 PC에 보낼 서버는 dotnet publish Server/Dodgeball.Server.csproj -c Release -p:PublishProfile=WindowsStandalone 으로 만드세요.
   Server/publish/win-x64 폴더의 내용 전체를 게임 빌드의 Server 폴더에 복사합니다.
   기존 배포본에서 Microsoft.NETCore.App 10.0.0 오류가 나면 게임을 종료하고 런타임을 포함한 Server 폴더로 교체하세요.

검증 명령
dotnet Server/bin/Release/net10.0/Dodgeball.Server.dll --self-test
dotnet Server/bin/Release/net10.0/Dodgeball.Server.dll --network-test
dotnet Server/bin/Release/net10.0/Dodgeball.Server.dll --lan-test

프로토타입 범위
- 방은 하나, 플레이어는 두 명입니다. 세 번째 접속은 거절합니다.
- 방 검색만 UDP 브로드캐스트를 사용하며, 게임 통신과 서버 판정은 직접 구현한 C# TCP 소켓 서버를 그대로 사용합니다.
- 방장이 연 서버는 게임 종료 시 함께 종료됩니다. 방장 프로세스가 비정상 종료된 경우에도 서버가 감지하고 종료합니다.
- 접속 종료 시 남은 플레이어는 대기로 돌아갑니다. 새 플레이어 접속 시 새 경기를 시작합니다.
- 고지연 환경의 판정 시점 되감기, 랭크/계정, 다중 방, 영속 데이터, 정식 매칭 서비스는 포함하지 않습니다.
- 빠른 공은 서버에서 이동 구간 전체를 검사해 얇은 벽을 관통하지 않도록 합니다.
- 서버 충돌은 상자 지형과 단순화한 플레이어 형태를 사용합니다. Unity 물리 엔진을 별도 서버에서 실행하지 않습니다.
- 흰색 로우폴리 인간형과 4개의 Blender 키프레임 애니메이션을 사용합니다.
