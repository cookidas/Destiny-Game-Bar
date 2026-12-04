# Destiny Game Bar v1.0.5

- 게임 고부하(난전 등 GPU 점유율 높은 상황)에서 스크롤·드래그가 버벅이던 문제를 개선하기 위해 WebView2 기본 렌더링 백엔드를 **Windows WARP (`--use-angle=warp`)**로 적용
- **DIM 드래그 보정(`DragBridge.js`) 최적화 및 버그 수정**:
  - 아이템을 잡은 클릭 지점에 커서와 미리보기 이미지 위치가 정확히 맞도록 오프셋 보정
  - `requestAnimationFrame` 프레임 합치기, 읽기→쓰기(`translate3d`) 순서 분리, 60ms 히트테스트 쓰로틀링, 드래그 중에만 `pointermove` 리스너 동적 연결
  - 연속 드래그 중 DIM DOM 리렌더링·포인터 이탈·`pointerup` 누락으로 드래그가 끊기던 문제 방지(`setPointerCapture`, 4px 시작 임계값, 잔여 상태 자동 복구)
- 패키지 및 어셈블리 버전 **1.0.5.0** (기존 앱 식별자·서명 인증서 유지)

## 설치

**DestinyGameBar_1.0.5.0_x64.zip**을 압축 해제하고 위젯을 닫은 뒤 **install.bat**을 실행하세요. 인증서 등록 권한 요청을 승인하면 앱 패키지를 설치합니다. 기존 앱을 먼저 제거할 필요는 없습니다.

## 검증 범위

Release/x64 빌드, `drag-bridge.test.mjs`(10개 DOM 계약 테스트 + React DnD 16.0.1 통합 테스트), 14개 바로가기·11개 언어·`DomTranslator.js` 패키징, 배포 파일 해시와 MSIX/EXE 서명을 확인했습니다.
