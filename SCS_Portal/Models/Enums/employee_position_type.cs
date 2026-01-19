using System.ComponentModel;

namespace SCS_Portal.Models.Enums
{
    public enum employee_position_type
    {
        [Description("Director")]
        Director = 01,

        [Description("Office Management")]
        OfficeManagement = 02,

        [Description("Factory Management")]
        FactoryManagement = 03,

        [Description("Factory Division")]
        FactoryDivision = 04,

        [Description("Office Division")]
        OfficeDivision = 05,

        [Description("Handicap")]
        Handicap = 06,

        [Description("Trainee")]
        Trainee = 07
    }
}
