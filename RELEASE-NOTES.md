# Destiny Game Bar v1.0.6

- **번역 안정성 및 오류 처리 개선**:
  - 페이지 이동·언어 변경·위젯 일시정지/종료 시 진행 중인 번역 요청을 즉시 취소(`CancellationToken` + 세대 카운터)해 이전 페이지 번역 결과가 새 페이지에 잘못 적용되는 경쟁 상태 차단
  - HTTP 429(요청 한도 초과)·5xx·네트워크 오류 시 단건 폴백 요청이 연쇄 폭주하던 문제 수정(배치 응답 스키마 불일치 시에만 단건 폴백 수행)
  - 번역 캐시를 2,000건 상한 스레드-안전 LRU 캐시로 전환하고 한국어 용어집 정규식을 컴파일(`RegexOptions.Compiled`)해 장기 실행 시 메모리 증가 및 CPU 부하 완화
- **DOM 번역기(`DomTranslator.js`) 안전성 강화**:
  - 번역 응답에서 링크·강조 등 대화형 인라인 태그(`<gN>`)가 누락되면 해당 블록을 원문 그대로 유지해 링크·버튼 유실 방지
  - SPA 리렌더링으로 분리된(`isConnected === false`) 노드를 안전하게 건너뛰도록 보강
- **내부 구조 리팩터링 및 자동 검증 확대**:
  - `MainPage.xaml.cs`에서 바로가기 카탈로그(`ShortcutCatalog.cs`)와 번역 엔진(`TranslationService.cs`)을 독립 모듈로 분리
  - `dom-translator.test.mjs` 및 `Test-Translation.ps1` 단위 테스트 추가, `Build-Release.ps1`의 `install.bat` 버전 자동 동기화 및 임시 폴더 정리 적용
- 패키지 및 어셈블리 버전 **1.0.6.0** (기존 앱 식별자·서명 인증서 유지)

## 설치

**DestinyGameBar_1.0.6.0_x64.zip**을 압축 해제하고 위젯을 닫은 뒤 **install.bat**을 실행하거나 **DestinyGameBar_1.0.6.0_Setup.exe**를 실행하세요. 인증서 등록 권한 요청을 승인하면 앱 패키지를 설치합니다. 기존 앱을 먼저 제거할 필요는 없습니다.

## 검증 범위

Release/x64 빌드, `drag-bridge.test.mjs`(10개 DOM 계약 테스트 + React DnD 16.0.1 통합 테스트), `dom-translator.test.mjs`(5개 스위트), `Test-Shortcuts.ps1`, `Test-Translation.ps1`, `Test-Release.ps1`, `Test-Installer.ps1` 전체 통과 및 배포 파일 해시·MSIX/EXE 서명을 확인했습니다.
