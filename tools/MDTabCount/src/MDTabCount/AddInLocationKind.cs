// Tab locations that participate in the Navisworks 2017-2022 "10 add-ins" crash .
// Author: MD (Mayank Dholariya)
namespace MDTabCount
{
    public enum AddInLocationKind
    {
        Other = 0,
        AddIn = 1,
        Import = 2,
        Export = 3
    }

    public static class TabNames
    {
        public const string ToolAddIns = "Tool add-ins";
        public const string Import = "Import";
        public const string Export = "Export";

        public static string Of(AddInLocationKind kind)
        {
            switch (kind)
            {
                case AddInLocationKind.AddIn: return ToolAddIns;
                case AddInLocationKind.Import: return Import;
                case AddInLocationKind.Export: return Export;
                default: return null;
            }
        }
    }
}
