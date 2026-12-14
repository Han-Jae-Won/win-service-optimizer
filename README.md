# win-service-optimizer

윈도우의 불필요한 서비스를 끄고, 언제든 원래대로 되돌릴 수 있는 **쉬운 한글 프로그램**입니다. 개인용으로 만듭니다.

## 진행 계획

1. **끌 서비스 목록 정하기** — `data/services.json` (안전 / 주의 / 끄지 마세요)
2. **기본 프로그램 만들기** — C# (.NET) 윈도우 프로그램, 체크박스 목록과 "최적화 실행" / "원래대로 되돌리기" 버튼, 실행 전 자동 백업
3. **안전장치와 테스트** — 관리자 권한 확인, 작업 기록, 복원 지점 생성, 실제 PC 테스트

## 받는 법과 쓰는 법

1. 저장소의 **Actions** 탭 → 가장 최근 "빌드" → 아래 **Artifacts**에서 `WinServiceOptimizer`를 내려받아 압축을 풉니다.
2. `WinServiceOptimizer.exe`를 실행합니다. 관리자 권한을 묻는 창이 뜨면 "예"를 누릅니다.
3. 체크된 서비스를 확인하고 **최적화 실행**을 누릅니다.
4. 문제가 생기면 **원래대로 되돌리기**를 누릅니다.

백업과 작업 기록은 `C:\ProgramData\WinServiceOptimizer` 폴더(`backup.json`, `log.txt`)에 저장됩니다.

## 폴더 구조

- `data/services.json` — 서비스 목록 (등급, 기본 체크 여부, 한글 설명)
- `src/WinServiceOptimizer/` — 프로그램 소스 (C#, .NET 8, WinForms)
- `.github/workflows/build.yml` — GitHub에서 exe를 자동으로 만드는 설정

## 서비스 등급

- **safe (안전)**: 기본으로 체크됨
- **caution (주의)**: `defaultOn`이 true인 것만 기본으로 체크됨 (이 PC 기준: Xbox 관련 4개, 생체 인식)
- **never (끄지 마세요)**: 프로그램이 절대 건드리지 않음 (한글 입력, 소리, 인터넷, 업데이트, 보안 등)
