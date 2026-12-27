using UnityEngine; namespace Quest3TriggerUI { internal static partial class UiAssistHudLink {
        private static int GridInsertIndex(Vector2 p, RectTransform cells,
            int count)
        {
            if (cells == null || count <= 0) return -1;
            GridLayoutGroup grid = cells.GetComponent<GridLayoutGroup>();
            float left = grid != null ? grid.padding.left : FavPad;
            float right = grid != null ? grid.padding.right : FavPad;
            float top = grid != null ? grid.padding.top : 0f;
            float bottom = grid != null ? grid.padding.bottom : FavPad;
            // Cell metrics come from the grid itself — the preset dock's
            // cells are shorter than the favorites grid's.
            float cellW = grid != null ? grid.cellSize.x : FavCellW;
            float cellH = grid != null ? grid.cellSize.y : FavCellH;
            float spX = grid != null ? grid.spacing.x : FavSpacing;
            float spY = grid != null ? grid.spacing.y : FavSpacing;
            int cols = grid != null ? grid.constraintCount : FavColumns;
            float x = Mathf.Clamp(p.x - left, 0f,
                Mathf.Max(0f, cells.rect.width - left - right - 1f));
            float y = Mathf.Clamp(-p.y - top, 0f,
                Mathf.Max(0f, cells.rect.height - top - bottom - 1f));
            int col = Mathf.Clamp(
                Mathf.FloorToInt(x / (cellW + spX)), 0, cols - 1);
            int row = Mathf.Max(0,
                Mathf.FloorToInt(y / (cellH + spY)));
            int idx = Mathf.Min(row * cols + col, count);
            if (idx < count &&
                x - col * (cellW + spX) > (cellW + spX) * 0.5f)
                idx++;
            return Mathf.Clamp(idx, 0, count);
        }
}}