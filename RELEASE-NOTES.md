# Destiny Game Bar v1.0.8

- **Destiny Portal(차원문) 바로가기 추가**:
  - 주간 추천 레이드·던전, 왜곡, 잊혀진 구역, 그랜드마스터 선봉대 경보, 에버버스 순환, 쥴 판매 품목을 한눈에 보는 팬 사이트 **Destiny Portal(차원문)** (`https://destiny-portal.destiny-vaultd2kr.workers.dev/`) 바로가기 및 64×64 공식 파비콘(`DestinyPortalFavicon.png`) 추가
  - 즐겨찾기 선택 메뉴(⋮)와 상단 바로가기 바 모두 **Black Armory 바로 다음 위치(14번째)**에 배치(기존 저장된 사이트 선택 상태 유지)
- **문서 및 자동 검증 갱신**:
  - `README.md`, `README.ko.md`, `THIRD-PARTY-NOTICES.md` 사이트 목록 및 파비콘 출처 반영
  - `Test-Shortcuts.ps1` 및 `Test-Release.ps1` 16개 바로가기 순서·설정 저장·패키징 파비콘 검증 갱신
- 패키지 및 어셈블리 버전 **1.0.8.0** (기존 앱 식별자·v1.0.7 서명 인증서 유지)

## 설치

**DestinyGameBar_1.0.8.0_x64.zip**을 압축 해제하고 실행 중인 위젯(`DimGameBar`)을 닫은 뒤 **install.bat**을 실행하거나 **DestinyGameBar_1.0.8.0_Setup.exe**를 실행하세요. 기존 앱을 먼저 제거할 필요는 없습니다.

## 검증 범위

Release/x64 빌드, `drag-bridge.test.mjs`(10개 DOM 계약 테스트 + React DnD 16.0.1 통합 테스트), `dom-translator.test.mjs`(5개 스위트), `Test-Shortcuts.ps1`(16개 바로가기), `Test-Translation.ps1`, `Test-Release.ps1`, `Test-Installer.ps1` 전체 통과 및 배포 파일 해시·MSIX/EXE 서명을 확인했습니다.
