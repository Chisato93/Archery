# 사용자별 문서 변경과 Excel 병합

## 개인 작업

1. `Docs/Info.Properties`에 `UserAccount:{kyumin}`처럼 개인 계정을 지정하고 `Docs\Setting.bat`을 실행한다.
   설정은 사용자별 Project, Test, Error, Archive JSON을 빈 배열로 준비하며 기존 파일은 유지한다.
2. 작업 브랜치에서는 본인의 `{User}_{Book}.json`에 변경할 행만 작성한다. 같은 시트·ID의 항목은 기존 JSON 객체를 수정한다.
   Excel은 공통 브랜치의 기준본으로 유지한다. 다른 사용자의 JSON을 덮어쓰지 않는다.
3. 저장소 루트의 명령 프롬프트에서 `Docs\Merge.bat --check`를 실행한다. 이 명령은 Excel과 백업에 쓰지 않는다.
   Windows에서 Docker Compose v2 이상과 실행 중인 Linux 컨테이너 엔진이 필요하다.
   Windows PATH에 docker.exe가 없으면 기본 WSL 배포판의 Docker를 사용한다.
   첫 빌드에는 Python 3.12 이미지와 openpyxl 3.1.5를 내려받을 인터넷 연결이 필요하다.
   로컬 Python과 pip는 필요 없다. 이후 빌드에는 Docker 캐시를 사용한다.

일반 `docker compose up`은 docs 서비스를 시작하지 않는다. 배치는 매번 백엔드 없이 일회용 컨테이너를 실행한다.
저장소 루트에서 Linux 또는 WSL로 직접 검사하려면 `docker compose run --rm --no-deps --build docs --check`를 사용한다.
컨테이너의 /docs는 로컬 Docs 폴더에 연결된다. **인수를 생략하면 실제 Excel 병합과 백업을 수행한다.**
Docker 연결 오류가 발생하면 엔진 실행 상태와 해당 환경의 `docker compose version`을 확인한다.

### 예시

`kyumin_Test.json`의 홈 시트에 테스트를 추가하는 예시다.

```json
[
  {
    "sheet": "홈",
    "id": "HOME-001",
    "before": null,
    "values": ["홈 표시", "앱 설치", "1. 앱 실행", "홈 화면이 열린다."]
  }
]
```

- 새 항목은 `before: null`을 사용한다. 기존 ID 수정은 먼저
  `Docs\Merge.bat --snapshot Test "홈" HOME-001`로 현재 행을 읽는다.
  출력 객체에서 `before`는 유지하고 `values`만 변경한다. 병합된 항목을 다시 수정할 때는 새 스냅샷을 받는다.
- `values`는 ID를 제외한 **전체 열**을 시트 순서대로 지정한다. 빈 셀은 null로 쓰고 수식은 넣지 않는다.
  Project의 설계 시트는 `Category|Principle`을 ID로 쓰고 지침 한 칸을 values로 쓴다.
  표는 기존 ID 헤더가 있는 시트를 사용한다. 행 삭제와 표 구조 변경은 자동화 범위에 포함하지 않는다.
- Archive는 `sheet`를 `목차`로 지정하고 ID는 `K-005` 형태로 쓴다.
  `values` 예시는 `["Backend","제목","요약","2026-12-15","K-005 제목","본문 첫 줄","본문 둘째 줄"]`이다.
  상세 탭과 왕복 링크도 생성한다. 기존 등록일과 시트 이름은 유지한다. 링크가 걸린 본문 변경이나 기존 줄 삭제는 차단한다.

## 통합 담당자

1. 공통 브랜치에서 각 작업 브랜치의 JSON을 Git으로 병합한 뒤 Excel을 닫는다. Merge.bat은 Git 명령을 실행하지 않는다.
2. `Docs\Merge.bat --check`로 확인한다. 같은 ID에 서로 다른 값이 있거나 원본이 달라졌다면
   표시된 파일과 행을 비교하고 작성자와 합의한 변경만 남긴다. 동일한 변경은 한 행으로 합친다.
3. `Docs\Merge.bat`을 실행한다. 변경된 통합 문서는 임시 파일로 저장하고 재검증한 뒤
   `Docs/Backups/YYYYMMDD_HHMMSS_ffffff/`에 원본을 복사하고 교체한다. 교체 실패 시 이전 파일 복원을 시도한다.
   강제 종료 시 백업과 파일 상태를 확인한다. 실행 중인 프로세스가 없을 때만 남은 `Docs/Documents/.merge-lock` 폴더를 정리한다.
4. 결과를 검토하고 공통 브랜치에 갱신한 Excel을 커밋한다. JSON은 유지한다.
   통합 문서의 숨김 시트 `_JSON_Merge`가 사용자 파일명과 변경 내용의 해시를 기록해 재실행을 건너뛴다.
   숨김 시트를 삭제하거나 JSON 파일명을 바꾸면 이전 변경이 다시 검사된다.
   여러 브랜치가 각자 Excel을 커밋하거나 같은 사용자의 JSON을 동시에 수정하면 Git 충돌이 여전히 가능하다.
