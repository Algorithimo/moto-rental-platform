# V12: the approval of the owner

2026-12-30, in the conversation of the project. Recorded by the author of the page from what the coordinating session relayed. The question and the answer are in Portuguese, as they were.

Before the question the owner received a summary with the seven sequence drawings and what was left out, and then images of the nine drawings. He was told that three small corrections of text would follow, and that the drawing of the photo would be updated if #24 entered first.

Question:

> Posso registrar a sua aprovação da página de colaborações e fazer o merge do PR 330 na main, e registrar o "pode seguir" do LCA?

Answer, whole:

> Aprovado continue

## The record

```
$ grep -n 'collaborations.md' docs/milestones.md | cut -c1-200
43:The go was asked by message, in the same question that asked for the approval of the [collaborations](collaborations.md) (#89); the question and the answer are in the [evidence of #89](milestone-2/
59:| [Collaborations](collaborations.md) | 1.0 | Written on 2026-12-30 (#89); approved by the owner on 2026-12-30, after a summary with the seven sequence drawings and images of the nine drawings; he 
exit 0

$ sed -n 3p docs/collaborations.md | cut -c1-200
Version 1.0, 2026-12-30. Checked against the code at commit `0dfed68`. **Approved by the owner on 2026-12-30** ([milestones](milestones.md)). Steps 27 and 28 of the method ([scope](scope.md)). Derived
exit 0

```
