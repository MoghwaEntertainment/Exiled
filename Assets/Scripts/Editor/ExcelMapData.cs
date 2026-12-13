using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Exiled.EditorTools
{
    public sealed class ExcelMapData
    {
        public sealed class Block
        {
            public int Type, X, Y, Width, Height;
        }

        public string SceneName { get; private set; }
        public int Width { get; private set; }
        public int Height { get; private set; }
        public SortedDictionary<int, Dictionary<int, string>> CameraRows { get; set; }
        public SortedDictionary<int, Dictionary<int, string>> DecorRows { get; set; }
        public int SpawnX { get; private set; } = -1;
        public int SpawnY { get; private set; }
        public string SpawnCell { get; private set; }
        public List<Block> Blocks { get; } = new List<Block>();

        public static ExcelMapData Parse(SortedDictionary<int, Dictionary<int, string>> rows)
        {
            if (!rows.TryGetValue(1, out var header) || !header.TryGetValue(0, out string name)
                || string.IsNullOrWhiteSpace(name))
                throw new InvalidDataException("Map!A1 — 씬 이름을 입력하세요.");

            name = name.Trim();
            if (Regex.IsMatch(name, @"[\p{Cc}<>:""/\\|?*.]|^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                throw new InvalidDataException($"Map!A1 — 확장자와 경로 문자가 없는 유효한 씬 이름을 입력하세요 ({name}).");

            var map = new ExcelMapData { SceneName = name };
            var previous = new Dictionary<(int x, int width, int type), Block>();
            int lastRow = 1;
            foreach (var row in rows)
            {
                int r = row.Key;
                if (r != lastRow + 1) previous.Clear();
                var current = new Dictionary<(int x, int width, int type), Block>();
                int start = 0, end = 0, type = 0;

                void FinishRun()
                {
                    if (type == 0) return;
                    var key = (start, end - start, type);
                    if (!previous.TryGetValue(key, out var block))
                    {
                        block = new Block { Type = type, X = start, Width = end - start };
                        map.Blocks.Add(block);
                    }
                    block.Height++;
                    block.Y = r; // 마지막 행이 결정되면 아래쪽 기준 좌표로 변환한다.
                    current.Add(key, block);
                }

                foreach (var cell in row.Value.OrderBy(c => c.Key))
                {
                    string value = cell.Value?.Trim();
                    if (string.IsNullOrEmpty(value)) continue;
                    int x = cell.Key;
                    if (r == 1)
                    {
                        if (x != 0) throw new InvalidDataException($"Map!{Column(x)}1 — 첫 행은 A1만 사용합니다.");
                        continue;
                    }
                    if (value == "10")
                    {
                        if (map.SpawnCell != null)
                            throw new InvalidDataException($"Map!{Column(x)}{r} — 시작점이 {map.SpawnCell}과 중복됩니다.");
                        map.SpawnCell = Column(x) + r;
                        map.SpawnX = x;
                        map.SpawnY = r;
                        value = "0";
                    }
                    if (value.Length != 1 || value[0] < '0' || value[0] > '3')
                        throw new InvalidDataException($"Map!{Column(x)}{r} — 값 {value}, 허용 값 0~3, 10");

                    map.Width = Math.Max(map.Width, x + 1);
                    map.Height = r - 1;
                    int next = value[0] - '0';
                    if (x != end || next != type)
                    {
                        FinishRun();
                        start = x;
                        type = next;
                    }
                    end = x + 1;
                }
                FinishRun();
                previous = current;
                lastRow = r;
            }

            if (map.Blocks.Count == 0)
                throw new InvalidDataException("Map!A2 — 지형이 없습니다. A2부터 1~3을 입력하세요.");
            foreach (var block in map.Blocks) block.Y = map.Height + 1 - block.Y;
            if (map.SpawnCell != null)
            {
                map.SpawnY = map.Height + 1 - map.SpawnY;
                bool Solid(int y) => map.Blocks.Exists(b => map.SpawnX >= b.X && map.SpawnX < b.X + b.Width
                    && y >= b.Y && y < b.Y + b.Height);
                if (!Solid(map.SpawnY - 1) || Solid(map.SpawnY + 1))
                    throw new InvalidDataException($"Map!{map.SpawnCell} — 시작점 바로 아래에 지형(1~3)을 놓고 위 한 칸은 비우세요.");
            }
            return map;
        }

        static string Column(int index)
        {
            string result = "";
            for (; index >= 0; index = index / 26 - 1)
                result = (char)('A' + index % 26) + result;
            return result;
        }
    }
}
