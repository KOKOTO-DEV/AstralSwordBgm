# Astral Sword BGM 1.0.0 소스

Windows용 BepInEx 6 IL2CPP 플러그인과 .NET Framework 설치 프로그램입니다.

## 빌드

필수: .NET SDK(6 이상), Windows .NET Framework 4.x 컴파일러,
BepInEx 6 IL2CPP가 설치되어 있고 1회 실행하여 interop 어셈블리가 생성된 게임 폴더.
게임 DLL과 BepInEx는 소스 패키지에 포함하지 않습니다.

PowerShell에서 실행:

```powershell
.\Build.ps1 -GameDir 'D:\SteamLibrary\steamapps\common\Astral Party\8vJXnINT'
```

다른 PC에서는 실제 AstralParty_INT.exe 및 BepInEx가 있는 폴더를 지정하세요.
결과는 dist/의 배포 ZIP과 설치 EXE입니다. -OutDir 옵션으로 경로를 변경할 수 있습니다.
빌드 중간 파일은 출력 폴더의 .build-*에 생성됩니다.

## 구성

- Plugin/Plugin.cs: 성검 조건 감지, 음량 연동, 전투 일시정지/재개
- Plugin/NativeGameData.cs: 게임의 IL2CPP 메타데이터 및 상태 읽기
- Plugin/WaveLoop.cs: 소프트웨어 음량 조절을 사용하는 Windows waveOut 재생
- Installer/Setup.cs: 게임 경로 검색, 설치 전 검사, SHA-256 검증, 백업과 실패 복구
- Assets/hero.wav: 사용자가 제공한 음원을 PCM으로 변환한 재생 리소스

## 동작과 제한

성검 2단계 완료 또는 성검 영웅 버프를 감지하여 전환합니다.
전투 중에는 성검 곡을 멈추고 게임 음악을 복원하며 종료 후 이어 재생합니다.
리플레이 점프 직후에는 다음 턴 진행에서 음악 상태가 다시 반영될 수 있습니다.
현재 게임 버전의 내부 타입과 필드에 의존하므로 게임 업데이트 후 호환성 확인이 필요합니다.

음원과 게임, BepInEx 및 제3자 라이브러리의 권리는 각각 원권리자에게 있습니다.
이 패키지는 해당 자료의 권리나 재배포 허가를 부여하지 않습니다.
설치 프로그램은 코드 서명되지 않은 로컬 빌드입니다.
