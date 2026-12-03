using System;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    /// <summary>
    /// 대사창의 초상 칸 — 자리와 크기를 프레임마다 다시 맞춘다. PlayDialogueBox가 칸을 세울 때 붙인다.
    /// 값은 앱이 넘긴 함수가 낸다(대사창 그림의 왼쪽 아래 귀 기준, 캔버스 px). 값의 집을 재생 중에 고치면 바로 따라가고,
    /// 대사창의 자리가 바뀌어도(화면 크기) 귀에 붙어 있다. 칸의 모양은 찍힌 그림과 같은 비율로 온다 — 찌그러지지 않는다.
    /// 칸이 대사창 그림의 아래 변보다 내려가면 그 몫을 잘라 낸다(칸을 줄이고 그림의 아래를 같은 비율만큼 덜 쓴다) —
    /// 초상은 위로는 대사창 밖으로 솟지만(머리) 아래로는 대사창 밖에 그리지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayPortraitCell : MonoBehaviour
    {
        private RectTransform _box;
        private Func<Rect> _readCell;
        private RawImage _image;

        public void Bind(RectTransform box, Func<Rect> readCell)
        {
            _box = box;
            _readCell = readCell;

            Fit();
        }

        private void LateUpdate() => Fit();

        private void Fit()
        {
            if (_readCell == null)
                return;

            Rect cell = _readCell();

            // 대사창 그림의 왼쪽 아래 귀(부모 좌표). 그림이 없으면 부모의 피벗에서 잰다.
            Vector2 corner = _box != null
                ? (Vector2)_box.localPosition + _box.rect.min
                : Vector2.zero;

            // 대사창 아래 변(칸 좌표의 y = 0) 밑으로 내려간 몫 — 그림이 없으면 자를 변이 없다.
            float cut = _box != null && cell.height > 0f ? Mathf.Clamp(-cell.y, 0f, cell.height) : 0f;
            float kept = cell.height - cut;

            RectTransform rect = (RectTransform)transform;
            rect.localPosition = corner + new Vector2(cell.x, cell.y + cut);
            rect.sizeDelta = new Vector2(cell.width, kept);

            if (_image == null)
                _image = GetComponent<RawImage>();

            if (_image != null)
                _image.uvRect = cell.height > 0f ? new Rect(0f, cut / cell.height, 1f, kept / cell.height) : new Rect(0f, 0f, 1f, 1f);
        }
    }
}
