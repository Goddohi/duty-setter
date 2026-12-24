# 근무표 2.1.0 Store 제출 자료 재검토 · 2026-12-25

[직전 검토](review-2026-12-25-store-2.1.0.md)의 6건만 확인했다. WPF 기준 커밋은 `05254e9`, market은 `de8b3a1`이다. **P1 1건·P2 3건·P3 1건 해결, P3 1건은 Git 단계에서 처리할 비차단 항목**이다.

## 항목별 판정

아래 market 문서 경로는 `docs/store-submission/2.1.0/` 기준이다.

| 항목 | 판정 | 확인 결과 |
|---|---|---|
| P1-1 이메일 공개 범위 | 해결 | 두 작업트리의 변경·미추적 파일을 검사했다. 승인된 주소는 WPF `site/privacy/index.html:33,42`와 `site/support/index.html:37,46`에만 있다. 표시 주소와 메일 링크 4개가 승인값과 일치한다. 이전 공개 범위 밖 7개 파일에서 주소가 사라졌다. WPF `docs/release/msix.md:63–73`과 market `링크-및-상태.txt:5–6,29–36`은 지원 페이지를 참조하고 공개 원본을 `site/`로 한정한다. |
| P2-1 MSIX 선택 경로 | 해결 | market `처음부터-따라하기.html:108–113`과 WPF `docs/release/msix.md:61–63,91` 모두 WPF의 `artifacts/release-2.1.0/DutySetter-2.1.0-x64.msix`를 가리킨다. 파일에서 직접 계산한 SHA-256이 두 문서와 일치했다. |
| P2-2 상점 입력 기준판 | 해결 | WPF의 기존 제출 문안과 안내 사본이 없어졌고 `docs/release/msix.md:63`은 market판을 지정한다. market `Store-입력문구.txt:22–37,56–70`과 `처음부터-따라하기.html:141–155,169–175`의 기능 15개와 캡션 5개가 일치한다. 확정한 칸을 유지하는 다시 만들기가 두 문서에 들어 있고, 파일명도 상점용 PNG 5장과 일치한다. |
| P2-3 기본 교대 안내 | 해결 | WPF `site/support/index.html:26`은 기본 3교대에서 ‘월수금’과 ‘저녁’을 선택하도록 안내한다. 공용 그림에 표시된 ‘오전·오후’는 22행에서 ‘주간·저녁’에 대응하는 예시라고 설명한다. 그림을 직접 열어 대조했다. |
| P3-1 사전 점검 설명 | 해결 | market `Store-입력문구.txt:11,31,50`과 `처음부터-따라하기.html:132,149,165`의 설명·기능·업데이트 문구가 모두 가능 근무를 제한한 경우의 인원 부족과 한 사람만 가능한 교대 안내로 좁혀졌다. |
| P3-2 스크린샷 Git 제외 | 확인·비차단 | market에는 `.gitignore`가 없고 `artifacts/store-2.1.0/`의 PNG 5장은 모두 미추적 상태다. 스테이징된 파일은 0개다. `스크린샷-계획.txt:8–9`와 사용자 지시에 따라 Git 단계에서 제출 문서 4개만 추가할 예정이다. |

제출용 MSIX SHA-256은 `e798681095e825b5033266ad7672632327c8f9121f298ef15ea18f913b8ebf94`이다.

## gh-pages 상대 경로

WPF `site/` 안의 HTML 3개와 PNG 1개를 그대로 `gh-pages` 루트에 놓는 조건으로 확인했다. 기준 URL은 `https://goddohi.github.io/duty-setter/`이다. HTML의 상대 참조 5개를 각 페이지 URL에 결합해 실제 파일명과 대소문자까지 비교했다.

| 출발 파일 | 상대 참조 | 해석한 공개 경로 |
|---|---|---|
| `index.html:6` | `support/`, `privacy/` | `/duty-setter/support/`, `/duty-setter/privacy/` |
| `index.html:7` | `images/roster.png` | `/duty-setter/images/roster.png` |
| `support/index.html:22` | `../images/roster.png` | `/duty-setter/images/roster.png` |
| `support/index.html:34` | `../privacy/` | `/duty-setter/privacy/` |

깨진 상대 경로는 0건이다. 모든 경로가 프로젝트 하위에 유지되며 공개 URL에 `site/`나 `docs/`가 붙지 않는다. 이번 검토는 로컬 게시 구조를 확인했다. 배포 후 공개 주소 3개의 HTTP 200 응답과 본문·그림·문의 링크 확인은 제출 전 단계에 남는다.

커밋 가능
