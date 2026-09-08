namespace UB.Web.Models.Common;

[Flags]
public enum PrivilegeFlags
{
    None = 0,

    Visible = 1,
    Enable = 2,
    Add = 4,
    Edit = 8,
    Delete = 16,
    Print = 32,
    Import = 64,
    Quick = 128,
    Copy = 256,
    Assign = 512,
    Convert = 1024
}