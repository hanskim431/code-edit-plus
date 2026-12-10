# Code Edit Plus (VS2019)

VS Code처럼 마우스·키보드로 편집하게 해 주는 Visual Studio 2019 확장입니다.

| 동작 | 결과 |
|---|---|
| 휠 버튼 누른 채 드래그 | 박스(열) 선택. 창 밖으로 끌면 자동 스크롤 |
| 박스 선택 중 ←→↑↓ / Home·End / Ctrl+←→ (Shift 조합 포함) | 박스를 줄마다 커서로 풀어 모든 커서가 함께 이동 (VS 기본은 커서 하나만 남음). Esc로 커서 하나로 |
| 괄호 위 또는 바로 뒤를 더블클릭 | `{ }`, `( )`, `[ ]` 안쪽 내용 선택 (괄호 제외) |
| 괄호 안 아무 곳에 캐럿 두기 | 캐럿을 감싸는 가장 가까운 괄호 쌍을 강조 |
| Shift+Alt+↑ / ↓ | 현재 줄(또는 선택한 줄들)을 위/아래로 복사하고 복사본으로 이동 |

Shift+Alt+↑↓는 VS에서 원래 키보드 박스 선택(`Edit.LineUpExtendColumn` / `Edit.LineDownExtendColumn`)이었는데, 이 확장이 그 명령을 줄 복사로 바꿉니다. 박스 선택은 Alt+드래그나 휠 드래그로 할 수 있습니다.

강조 색상은 **도구 → 옵션 → 환경 → 글꼴 및 색**에서 `Code Edit Plus - Enclosing Brackets` 항목으로 바꿀 수 있습니다.

- 주석과 문자열 안의 괄호는 짝 찾기에서 건너뜁니다(에디터 색상 분류 기준).
- 괄호가 아닌 곳을 더블클릭하면 원래대로 단어가 선택됩니다.
- Ctrl/Shift/Alt를 누른 채 더블클릭하면 이 확장이 끼어들지 않습니다.

## 설치

`CodeEditPlus.vsix`를 더블클릭하고 VS를 재시작합니다. 0.5.1 이하를 쓰고 있었다면 먼저 확장 관리에서 그 버전을 제거하세요 (0.6.0부터 확장 ID가 바뀌어 별개 확장으로 인식됨).
제거: **확장 → 확장 관리 → 설치됨 → Code Edit Plus → 제거**.

## 버전 기록

| 버전 | 변경 내용 |
|---|---|
| 0.6.0 | 확장 ID를 CodeEditPlus.*로 변경 (마켓 게시 전 정리) → **이전 버전을 제거하고 새로 설치해야 함**. 괄호 강조 색 설정 키도 새 이름으로 바뀌어 지정해 둔 색은 초기화됨. 아이콘·영문 설명·라이선스·태그 추가 |
| 0.5.1 | 오류 방어: 타이머·WPF 이벤트·마우스 처리·줄 복사에서 예외가 나도 VS가 종료되지 않고 그 동작만 건너뜀 |
| 0.5.0 | 이름을 Code Edit Plus로 변경 (키보드 기능도 늘어서) · 게시자 kimhans |
| 0.4.0 | 박스 선택에서 방향키 등을 누르면 줄마다 다중 커서로 풀어 함께 이동 (Code Outline 1.0.6~1.0.13에 잘못 들어가 있던 기능을 이쪽으로 옮김) |

## 빌드

VS 확장 개발 워크로드 없이 NuGet(Microsoft.VSSDK.BuildTools)으로 빌드합니다.

```powershell
& "C:\Program Files (x86)\Microsoft Visual Studio\2019\Community\MSBuild\Current\Bin\MSBuild.exe" src\CodeEditPlus\CodeEditPlus.csproj -restore -p:Configuration=Release
```

결과물: `src\CodeEditPlus\bin\Release\CodeEditPlus.vsix`

## 마켓플레이스 게시

`marketplace/` 폴더에 게시용 파일이 있습니다: `overview.md`(마켓 소개 페이지, 영문), `publishManifest.json`(VsixPublisher 설정).

- 웹: [marketplace.visualstudio.com/manage](https://marketplace.visualstudio.com/manage) → 게시자 `kimhans` → New extension → Visual Studio → VSIX 업로드, 소개에 `overview.md` 내용 붙여넣기
- 명령줄: `VsixPublisher.exe publish -payload <VSIX> -publishManifest marketplace\publishManifest.json -personalAccessToken <Azure DevOps PAT>`
  (VsixPublisher.exe는 Microsoft.VSSDK.BuildTools NuGet 패키지의 `tools\vssdk\bin` 안에 있음)
## 라이선스

MIT. [LICENSE](LICENSE) 참고.

