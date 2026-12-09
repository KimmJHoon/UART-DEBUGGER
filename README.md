# JH Package

HDE-1000 작업용 도구 모음. 탭 4개로 구성된 Windows 프로그램이다.

| 탭 | 하는 일 |
|---|---|
| Console | 시리얼 / SSH 콘솔 (최대 4분할) |
| Excel → LED NC | 색상표 Excel의 시트를 골라 LED NC 파일로 변환 |
| LED Packager | LED 시나리오를 묶어 bin 패키지 생성 |
| DATA Sheet | 부품 데이터시트 PDF를 표로 정리해 Excel로 저장 |

## 실행

`dist\JH_PACKAGE.exe` 하나만 있으면 된다. .NET 설치는 필요 없다.

DATA Sheet 탭만 아래 준비가 추가로 필요하다. 나머지 탭은 exe만으로 동작한다.

## DATA Sheet 탭

### 준비 (PC마다 한 번)

이 탭은 PC에 설치된 Claude Code를 뒤에서 실행해 PDF를 정리한다. Claude 구독(Pro / Max) 사용량으로 처리되고 API 키는 쓰지 않는다.

1. Node.js가 없으면 설치한다.
2. Claude Code를 설치한다.

   ```cmd
   npm install -g @anthropic-ai/claude-code
   ```

3. 터미널에서 `claude`를 실행하고 `/login`을 입력한다.
4. 로그인 방식은 **Claude account with subscription**을 고르고, 브라우저에서 구독 계정으로 승인한다.
5. 화면 상단에 `Claude Max`(또는 `Claude Pro`)가 보이면 `/exit`로 나온다.

데스크톱 앱(Claude)의 로그인과 터미널 `claude`의 로그인은 별개다. 데스크톱 앱에 로그인되어 있어도 3~5번은 따로 해야 한다.

### 사용법

1. DATA Sheet 탭에서 **PDF 선택**을 누르거나 PDF를 창에 끌어다 놓는다.
2. 정리가 끝날 때까지 기다린다. 66쪽짜리 W5500 데이터시트가 약 3분 걸렸다. 중간에 그만두려면 **취소**를 누른다.
3. 부품명, 요약, 시트별 표가 미리보기로 나온다. 위쪽 시트 이름을 눌러 표를 바꿔 본다.
4. **Excel로 저장**을 누르면 저장 위치를 고르는 창이 뜬다. **지우기**를 누르면 결과를 버리고 처음 화면으로 돌아간다.

### 결과물

- 시트 하나가 표 하나다. 첫 시트는 "개요"이고, 나머지는 부품 종류에 따라 달라진다 (절대 최대 정격, 전기적 특성, 핀맵, 레지스터, 타이밍, 설계 주의사항 등).
- 모든 시트의 마지막 열 "쪽"은 그 행의 근거가 된 PDF 쪽 번호다.
- 원문에 오기나 모순이 있으면 "원문 오류" 시트에 모인다.

### 주의

- **레지스터 주소, 비트 위치, 정격 같은 값은 코드나 회로에 쓰기 전에 "쪽" 열을 보고 원문과 대조한다.** 정리 결과는 틀릴 수 있다.
- 같은 PDF를 다시 넣으면 시트 구성이나 표현이 조금 달라질 수 있다.
- PDF는 약 23MB까지 넣을 수 있다.
- 글자를 선택할 수 없는 스캔본 PDF는 정확도가 떨어진다.
- 정리할 때마다 로그인한 계정의 구독 사용량이 줄어든다.

## 안 될 때

화면 아래 회색 줄에 나오는 메시지 기준이다.

| 메시지 / 증상 | 원인 | 할 일 |
|---|---|---|
| `Claude Code CLI를 찾지 못했습니다` | Claude Code가 없거나 PATH에 없음 | 위 "준비" 2번을 하고 **JH Package를 껐다 켠다**. 터미널에서 `claude --version`이 되는지 확인한다 |
| `Claude Code 로그인이 필요합니다` | 터미널 `claude`가 로그아웃 상태이거나 토큰 만료 | 터미널에서 `claude` → `/login` → 구독 계정 선택 |
| 로그인했는데도 계속 로그인하라고 나옴 | API(Console) 계정으로 로그인됨. `claude` 상단에 `Claude API`로 표시된다 | `/login`을 다시 하고 **Claude account with subscription**을 고른다 |
| `Claude Code 오류: ...` (limit, rate 등) | 구독 사용량 한도에 걸림 | 한도가 풀리는 시간까지 기다린 뒤 다시 시도 |
| `Claude Code가 결과 없이 끝났습니다` | CLI가 중간에 종료됨 | `claude update`로 최신 버전으로 올리고 다시 시도 |
| `PDF가 너무 큽니다` | 23MB 초과 | PDF를 필요한 장만 잘라서 넣는다 |
| `정리 결과를 읽지 못했습니다` / `정리 결과가 비어 있습니다` | 응답이 깨졌거나 내용이 없음 | 다시 시도. 반복되면 PDF를 나눠서 넣는다 |
| 몇 분이 지나도 안 끝남 | 쪽수가 많은 PDF | 더 기다리거나 **취소** 후 PDF를 나눠서 넣는다 |
| `저장 실패: ...` | 같은 이름의 파일이 Excel에 열려 있음 | Excel에서 그 파일을 닫거나 다른 이름으로 저장 |
| PDF를 끌어다 놓아도 반응 없음 | 정리 중이거나 PDF가 아님 | 정리가 끝난 뒤 `.pdf` 파일을 넣는다 |

## 빌드

.NET 9 SDK가 필요하다. 저장소 폴더(`JH_PACKAGE.sln`이 있는 곳)에서 실행한다.

개발 중 실행:

```cmd
dotnet run --project JH_PACKAGE
```

exe 하나로 뽑기 (결과: `dist\JH_PACKAGE.exe`):

```cmd
dotnet publish JH_PACKAGE\JH_PACKAGE.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -p:DebugSymbols=false -o dist
```

- JH Package가 실행 중이면 exe를 덮어쓰지 못해 실패한다. 먼저 프로그램을 끈다.
- `dist` 폴더는 `.gitignore`에 있어 git에 올라가지 않는다.
- 빌드할 때 나오는 `NU1903` (SSH.NET 취약성) 경고는 빌드 결과에 영향이 없다.
