# CLAUDE.md

국립수산과학원 어장환경관측자료 OpenAPI를 조회하는 Windows 프로그램(WinForms, 설치 없는 단일 exe)입니다.
사용자와는 한국어로 대화합니다.

## 빌드 · 테스트

SDK나 Visual Studio 없이, Windows에 기본으로 들어 있는 .NET Framework 4.x `csc.exe`로 빌드합니다.

```powershell
.\build.cmd              # dist\NifsOceanViewer.exe
.\build.cmd -Test        # + build\ApiTests.exe 빌드·실행 (샘플 파싱, 기간 분할, 모의 HTTP 서버)
.\build.cmd -Test -Live  # + 실제 NIFS 서버 호출 1회 (잘못된 키로 오류 응답 확인)
```

- `build.cmd`는 `build.ps1`을 `-ExecutionPolicy Bypass`로 실행하는 래퍼입니다. 그 프로세스에만 적용되고 PC의 실행 정책은 바꾸지 않습니다.
- 코드를 바꾸면 `.\build.cmd -Test`가 통과하는지 확인합니다.
- `dist/`, `build/`는 빌드 결과물이라 git에 올리지 않습니다.

## 코드 제약

- **C# 5 문법만** 씁니다. 내장 csc는 C# 5 컴파일러라서 `$"..."`, `?.`, `nameof`, `=>` 멤버, `out var`, 튜플은 컴파일되지 않습니다. async/await는 됩니다.
- `src/Program.cs`의 `[assembly: TargetFramework(".NETFramework,Version=v4.8")]`를 지우지 않습니다. 없으면 런타임이 호환 모드로 돌아 TLS 1.2가 꺼지고 HTTPS 호출이 실패합니다.
- C# 소스는 UTF-8로 읽습니다(`/codepage:65001`). `.ps1` 파일에는 **ASCII만** 씁니다. Windows PowerShell 5.1은 BOM 없는 .ps1을 ANSI로 읽기 때문입니다.
- 외부 패키지는 쓰지 않습니다. JSON은 `JavaScriptSerializer`(`MaxJsonLength = int.MaxValue`), HTTP는 `HttpWebRequest`를 씁니다.
- 참조 어셈블리 목록은 `build.ps1`의 `$refs`에 있습니다. 새 어셈블리가 필요하면 거기에 추가합니다.

## 구조

- `src/NifsApi.cs`
  - `DatasetDef.Sea` / `DatasetDef.River`: 필드 코드와 한글 이름
  - `NifsClient`: URL 생성, 1년 단위 `SplitRange`, `FetchRangeAsync`
  - `TableBuilder`: DataTable 변환, 측정일시 통합, 도분초 → 십진 좌표
  - `ApiException`: 결과 코드와 한글 설명
- `src/MainForm.cs`: 화면.
- `src/InquiryForm.cs`: 롱암몽키 기술문의 창(메뉴의 [기술문의]).
  - 문의 창구(GitHub Issues, 인스타그램 `@10n9_arm_monkey`)는 이 파일의 상수와 README의 '기술문의' 섹션 두 곳에 있습니다. 바꿀 때 둘 다 고칩니다.
  - 로고 `assets/longarmmonkey.png`는 `build.ps1`의 `/resource:`로 exe에 들어갑니다. 원본 로고가 바뀌면 `tools/make-logo.ps1 -Source <파일>`로 다시 만듭니다(흰 배경 16단계 회색 PNG).
- `src/Settings.cs`: `%APPDATA%\NifsOceanViewer\settings.ini`를 읽고 씁니다. 인증키는 DPAPI(CurrentUser)로 암호화합니다.
- `tests/ApiTests.cs`: 테스트 프레임워크 없는 콘솔 테스트입니다. `samples/`의 JSON과 TcpListener 모의 서버를 씁니다.

## API 메모

- 요청 주소는 `https://www.nifs.go.kr/OpenAPI_json?id={femoSeaList|femoRivList}&key=...&sdate=yyyymmdd&edate=yyyymmdd`입니다. 서버가 `/api/OpenAPI_json`으로 302 리다이렉트하고 UTF-8 JSON을 돌려줍니다.
- 한 번에 최대 1년까지만 조회됩니다.
- 결과 코드:
  - `00` 정상
  - `02` 인증키 오류, `04` 파라미터 오류: 바로 중단합니다.
  - 그 밖의 코드: 경고로 남기고 다음 구간을 계속 조회합니다.
- `Parse`가 처리하는 응답 차이:
  - 결과 키가 `resultMsg`일 때도 `resultMng`일 때도 있습니다.
  - `item`이 배열일 때도 단일 객체일 때도 있습니다.
- 인증키는 PC마다 앱에서 새로 입력합니다. 키나 `settings.ini`를 저장소에 커밋하지 않습니다.

## 스마트 앱 컨트롤(SAC)

- 코드 서명이 없어서, SAC가 켜진 PC에서는 새로 빌드한 `NifsOceanViewer.exe`나 `ApiTests.exe`가 차단될 수 있습니다. 메시지는 "An Application Control policy has blocked this file"입니다.
- 빌드할 때마다 exe 해시가 바뀌어 판정도 달라집니다.
- 차단되면 그대로 사용자에게 알립니다. SAC를 끄거나 우회하려고 하지 않습니다.

## 릴리스

1. `src/Program.cs`의 `AssemblyVersion`과 `AssemblyFileVersion`을 올리고 `.\build.cmd -Test`를 실행합니다.
2. 커밋하고 푸시합니다. 커밋 작성자는 `git config user.email`에 설정된 GitHub noreply 주소를 씁니다.
3. `gh release create vX.Y.Z dist\NifsOceanViewer.exe --title "vX.Y.Z" --notes-file <노트 파일>`로 릴리스를 만듭니다. 릴리스 노트에는 exe의 SHA-256(`Get-FileHash`)을 적습니다.
4. README의 다운로드 링크(`releases/latest/download/NifsOceanViewer.exe`)는 최신 릴리스를 자동으로 가리키므로 고칠 필요가 없습니다.
