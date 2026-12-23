# Destiny Game Bar v1.0.7

- **Black Armory 바로가기 추가**:
  - 무기 속성·스탯·처치 시간 계산 및 소지품 검색 팬 사이트 **Black Armory** (`https://destiny-armory.destiny-vaultd2kr.workers.dev/`) 바로가기 및 64×64 공식 파비콘(`BlackArmoryFavicon.png`) 추가
  - 즐겨찾기 선택 메뉴(⋮)와 상단 바로가기 바 모두 **D2RaidGuide 바로 다음 위치(13번째)**에 배치(기존 저장된 사이트 선택 상태 유지)
- **문서 및 자동 검증 갱신**:
  - `README.md`, `README.ko.md`, `THIRD-PARTY-NOTICES.md` 사이트 목록 및 파비콘 출처 반영
  - `Test-Shortcuts.ps1` 및 `Test-Release.ps1` 15개 바로가기 순서·설정 저장·패키징 파비콘 검증 갱신
- 패키지 및 어셈블리 버전 **1.0.7.0** (기존 앱 식별자 유지, 신규 자체 서명 인증서 적용 — `install.bat` 또는 `Setup.exe`로 인증서 등록 후 업데이트)

## 설치

**DestinyGameBar_1.0.7.0_x64.zip**을 압축 해제하고 위젯을 닫은 뒤 **install.bat**을 실행하거나 **DestinyGameBar_1.0.7.0_Setup.exe**를 실행하세요. 인증서 등록 권한 요청을 승인하면 앱 패키지를 설치합니다. 기존 앱을 먼저 제거할 필요는 없습니다.

## 검증 범위

Release/x64 빌드, `drag-bridge.test.mjs`(10개 DOM 계약 테스트 + React DnD 16.0.1 통합 테스트), `dom-translator.test.mjs`(5개 스위트), `Test-Shortcuts.ps1`(15개 바로가기), `Test-Translation.ps1`, `Test-Release.ps1`, `Test-Installer.ps1` 전체 통과 및 배포 파일 해시·MSIX/EXE 서명을 확인했습니다.
