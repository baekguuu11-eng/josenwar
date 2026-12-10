using System;
using System.IO;
using System.Text;

namespace JoseonWar.Data
{
    /// <summary>
    /// 데이터 폴더(StreamingAssets/Data)의 CSV를 모두 읽는다. Unity에 의존하지 않는다.
    /// 오류가 하나라도 있으면 null을 돌려주고, 모든 오류는 errors에 모인다.
    /// </summary>
    public static class GameDataLoader
    {
        public static GameData Load(string folder, DataErrors errors)
        {
            int before = errors.Count;

            string unitsText = ReadFile(folder, UnitTypeLoader.FileName, errors);
            string globalsText = ReadFile(folder, GlobalTableLoader.FileName, errors);

            UnitTypeTable units = unitsText != null ? UnitTypeLoader.Load(unitsText, errors) : null;
            GlobalTable globals = globalsText != null ? GlobalTableLoader.Load(globalsText, errors) : null;

            if (errors.Count != before || units == null || globals == null) return null;
            return new GameData(units, globals);
        }

        static string ReadFile(string folder, string fileName, DataErrors errors)
        {
            string path = Path.Combine(folder, fileName);
            try
            {
                return File.ReadAllText(path, Encoding.UTF8);
            }
            catch (FileNotFoundException)
            {
                errors.Add(fileName, 0, null, "파일이 없습니다(" + path + ")");
            }
            catch (DirectoryNotFoundException)
            {
                errors.Add(fileName, 0, null, "폴더가 없습니다(" + folder + ")");
            }
            catch (IOException e)
            {
                errors.Add(fileName, 0, null, "읽을 수 없습니다. 엑셀에서 열려 있으면 닫으세요(" + e.Message + ")");
            }
            catch (UnauthorizedAccessException e)
            {
                errors.Add(fileName, 0, null, "읽기 권한이 없습니다(" + e.Message + ")");
            }
            return null;
        }
    }
}
