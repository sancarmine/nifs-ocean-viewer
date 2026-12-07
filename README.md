# 어장환경관측자료 조회 (NIFS Ocean Viewer)

국립수산과학원 **어장환경관측자료 OpenAPI**(해수면 · 내수면 관측 정보)를 조회해 표로 보고, CSV로 저장하는 Windows 프로그램입니다.
설치 없이 exe 파일 하나로 실행됩니다.

## ⬇️ 다운로드

**[NifsOceanViewer.exe 다운로드](https://github.com/sancarmine/nifs-ocean-viewer/releases/latest/download/NifsOceanViewer.exe)** (약 111KB)

- 모든 버전과 변경 내역은 [Releases](https://github.com/sancarmine/nifs-ocean-viewer/releases) 페이지에 있습니다.
- 실행 환경: Windows 10 / 11. 필요한 .NET Framework 4.8은 Windows에 기본으로 들어 있어 별도로 설치할 것이 없습니다.

### 처음 실행할 때

1. 내려받은 `NifsOceanViewer.exe`를 더블클릭합니다.
2. **"Windows의 PC 보호"** 파란 창이 뜨면 **[추가 정보] → [실행]** 을 누릅니다. (처음 한 번만 뜹니다)

> [!WARNING]
> 이 exe는 코드 서명이 되어 있지 않습니다. **Windows 스마트 앱 컨트롤이 켜져 있는 PC에서는 실행이 차단될 수 있으며**,
> 앱별 예외를 허용하는 방법이 없습니다. 차단 여부는 Microsoft 클라우드 판정에 따라 PC·시점마다 달라질 수 있습니다.
> 스마트 앱 컨트롤 설정은 *설정 → 개인 정보 및 보안 → Windows 보안 → 앱 및 브라우저 컨트롤* 에서 확인할 수 있습니다.

## 사용 방법

1. **인증키 입력** — 국립수산과학원 홈페이지([www.nifs.go.kr](https://www.nifs.go.kr))에서 발급받은 OpenAPI 인증키를 입력합니다.
   (프로그램의 *도움말 → 인증키 발급 안내* 참고)
2. **구분 선택** — `해수면 관측 정보` 또는 `내수면 관측 정보`
3. **기간 선택** — 달력에서 직접 고르거나 `1개월 / 3개월 / 6개월 / 1년 / 3년` 버튼을 누릅니다.
4. **[조회]** 를 누르면 결과가 표로 표시됩니다.

### 주요 기능

| 기능 | 설명 |
| --- | --- |
| 1년 넘는 기간 조회 | API는 한 번에 최대 1년까지만 조회되므로, 1년 단위로 나눠 자동 조회한 뒤 합쳐서 보여 줍니다. 조회 중 취소 가능 |
| 한글 컬럼명 | API 문서의 항목명(수온-표층, 용존산소-저층 …)으로 표시. 체크박스로 영문 코드(TEMP_S …) 전환 |
| 측정일시 · 좌표 정리 | 년/월/일/시/분을 `측정일시` 한 칸으로 합치고, 도·분·초 좌표를 십진 좌표(위도/경도(십진))로 변환 |
| 검색 · 정렬 | 어장명(구역명) 필터, 컬럼 머리글 클릭 정렬, `Ctrl+C` 복사. 어장명·정점·측정일시 열은 가로 스크롤 시 고정 |
| CSV 저장 | Excel에서 한글이 깨지지 않도록 UTF-8(BOM)로 저장 (`Ctrl+S`) |
| JSON 저장 / 열기 | 조회 결과를 저장해 두었다가 **인터넷이나 인증키 없이** 다시 열기 가능. 창에 파일을 끌어다 놓아도 열림 |
| 인증키 저장 | 현재 Windows 사용자 계정으로 암호화(DPAPI)하여 `%APPDATA%\NifsOceanViewer\settings.ini`에 저장 |

### 인터넷 없이 보기

새 데이터를 받아올 때는 인터넷 연결이 필요합니다. 한 번 받아온 데이터는 *파일 → JSON으로 저장* 해 두면
*파일 → JSON 파일 열기* 로 오프라인에서도 볼 수 있습니다.
인증키가 없어도 [`samples`](samples) 폴더의 예제 파일(API 문서의 예시 데이터)로 화면을 확인해 볼 수 있습니다.

## 기술문의

<img src="assets/longarmmonkey.png" alt="롱암몽키 로고" width="120" align="right">

사용 중 궁금한 점이나 오류는 **롱암몽키**로 문의해 주세요. 프로그램에서는 상단 메뉴의 **[기술문의]** 를 누르면 문의 창이 열립니다.

- **GitHub Issues**: [github.com/sancarmine/nifs-ocean-viewer/issues](https://github.com/sancarmine/nifs-ocean-viewer/issues) — 다른 사용자의 질문과 답변도 함께 볼 수 있습니다.
- **인스타그램 DM**: [@10n9_arm_monkey](https://www.instagram.com/10n9_arm_monkey/)

문의할 때 프로그램과 Windows 버전(기술문의 창의 **[환경 정보 복사]** 버튼), 조회 조건과 오류 메시지를 함께 알려 주시면 더 빨리 확인할 수 있습니다.
GitHub Issues는 누구나 볼 수 있으니 **인증키는 적지 마세요.**

## 데이터 출처

국립수산과학원 어장환경관측자료 OpenAPI

| 데이터 | 요청 ID | 비고 |
| --- | --- | --- |
| 어장환경 해수면 관측 정보 | `femoSeaList` | 데이터 생성 주기 2~3개월 |
| 어장환경 내수면 관측 정보 | `femoRivList` | 데이터 생성 주기 2~3개월 |

- 요청 형식: `https://www.nifs.go.kr/OpenAPI_json?id={요청ID}&key={인증키}&sdate={yyyymmdd}&edate={yyyymmdd}`
- 실제 서버는 위 주소를 `/api/OpenAPI_json`으로 리다이렉트하며, 응답은 UTF-8 JSON입니다.
- 결과 코드: `00` 정상, `02` 인증키 오류(invalid license), `04` 파라미터 오류(check parameter)
- 내수면의 `CDT`, `CL`은 문서에서 모두 "염분"으로 표기되어 있어 화면에서는 `염분(CDT)`, `염분(CL)`로 구분합니다.

## 직접 빌드하기

Windows에 기본 내장된 .NET Framework C# 컴파일러(`csc.exe`)를 사용하므로 SDK나 Visual Studio를 설치할 필요가 없습니다.

```powershell
.\build.cmd              # dist\NifsOceanViewer.exe 생성
.\build.cmd -Test        # 파싱 · 기간 분할 · 모의 서버 테스트까지 실행
.\build.cmd -Test -Live  # 실제 NIFS 서버 호출 테스트 포함 (잘못된 키로 오류 응답 확인)
```

- `build.cmd`는 `build.ps1`을 실행해 주는 파일입니다. Windows 기본 설정(PowerShell 실행 정책 Restricted)에서는 `.ps1`을 바로 실행할 수 없는데,
  `build.cmd`는 이 빌드 한 번에만 실행 정책을 풀어 주므로 PC 설정을 바꾸지 않아도 됩니다.
- 다시 빌드하면 exe 파일 내용이 바뀌므로 스마트 앱 컨트롤 판정을 새로 받게 됩니다.

### 다른 컴퓨터에서 작업하기

Windows 10 / 11과 [Git](https://git-scm.com/download/win)만 있으면 됩니다.

```powershell
git clone https://github.com/sancarmine/nifs-ocean-viewer.git
cd nifs-ocean-viewer
.\build.cmd -Test
```

- 그다음부터는 `git pull`로 최신 코드를 받고 `.\build.cmd`로 다시 빌드하면 됩니다.
- 그 PC에서 처음 커밋하기 전에 작성자 정보를 한 번 설정합니다. 이메일은 GitHub *Settings → Emails* 에 있는 `…@users.noreply.github.com` 주소를 쓰면 개인 메일이 커밋에 남지 않습니다.
  ```powershell
  git config user.name "이름"
  git config user.email "아이디@users.noreply.github.com"
  ```
- 푸시하려면 그 PC에서 GitHub 로그인이 필요합니다. `gh auth login`으로 로그인하거나, 첫 `git push` 때 뜨는 로그인 창을 사용합니다.
- **인증키는 PC마다 프로그램에서 다시 입력합니다.** 저장된 키는 그 PC의 Windows 계정으로 암호화되어 있어 저장소에도 올라가지 않고 다른 PC로 옮겨지지도 않습니다.
- 스마트 앱 컨트롤이 켜진 PC에서는 새로 빌드한 exe나 테스트(`build\ApiTests.exe`) 실행이 차단될 수 있습니다.
- [Claude Code](https://claude.com/claude-code)로 작업할 때 필요한 빌드 방법 · 코드 제약 · 릴리스 절차는 [`CLAUDE.md`](CLAUDE.md)에 있습니다.

### 폴더 구조

```
src/
  Program.cs      진입점, 어셈블리 정보
  MainForm.cs     화면(WinForms)
  InquiryForm.cs  롱암몽키 기술문의 창
  NifsApi.cs      API 호출 · 응답 파싱 · 표 변환 · 기간 분할
  Settings.cs     설정 저장 (인증키 DPAPI 암호화)
tests/ApiTests.cs 콘솔 테스트 (모의 HTTP 서버 포함)
tools/make-icon.ps1 아이콘 생성 스크립트
tools/make-logo.ps1 롱암몽키 로고 변환 스크립트
samples/          API 문서의 예시 응답(JSON)
assets/app.ico    앱 아이콘
assets/longarmmonkey.png 롱암몽키 로고 (exe에 리소스로 포함)
app.manifest      DPI 인식 · 공용 컨트롤 설정
build.cmd         빌드 실행 파일 (build.ps1을 실행 정책과 상관없이 실행)
build.ps1         빌드 스크립트
CLAUDE.md         Claude Code용 작업 안내
.gitattributes    줄바꿈 규칙 (PC마다 git 설정이 달라도 같게 받아지도록)
LICENSE           MIT 라이선스
```

## 라이선스

[MIT License](LICENSE) — 코드를 자유롭게 사용 · 수정 · 배포할 수 있으며, 저작권 표시와 라이선스 문구를 함께 남겨야 합니다.
프로그램은 어떠한 보증도 없이 "있는 그대로" 제공됩니다.

이 라이선스는 이 프로그램의 코드에만 적용됩니다. 국립수산과학원 관측 데이터와 OpenAPI 이용은 국립수산과학원의 이용 조건을 따릅니다.
