namespace Desic.Application.Common;

// do not change existing values once they are used in production in case any log query infrastructure depends on them
public static class LogEvents
{
#pragma warning disable format
    internal const int Start                               = 10000000;

    #region Non Entity Specific
    public const int UnhandledException                    = Start;
    public const int RequestRejected                       = Start + 1;
    public const int RequestCancelled                      = Start + 2;
    public const int RequestRefusedByMode                  = Start + 3;
    #endregion

    internal const int StartEntities                       = Start + OffsetNonEntities;

    #region EntityTypes
    internal const int StartEntityTypes                    = StartEntities + OffsetEntity;
    public const int GetEntityType                         = StartEntityTypes + OffsetGet;
    public const int ListEntityTypes                       = StartEntityTypes + OffsetList;
    public const int SeedEntityTypes                       = StartEntityTypes + OffsetSeed;
    #endregion

    #region Labels
    internal const int StartLabels                         = StartEntityTypes + OffsetEntity;
    public const int GetLabel                              = StartLabels + OffsetGet;
    public const int ListLabels                            = StartLabels + OffsetList;
    public const int SeedLabels                            = StartLabels + OffsetSeed;
    #endregion

    #region Tags
    internal const int StartTags                           = StartLabels + OffsetEntity;
    #endregion

    #region Users
    internal const int StartUsers                          = StartTags + OffsetEntity;
    public const int CreateUser                            = StartUsers + OffsetCreate;
    public const int DeleteUser                            = StartUsers + OffsetDelete;
    public const int DisableUser                           = StartUsers + OffsetUpdate + 1;
    public const int EnableUser                            = StartUsers + OffsetUpdate + 2;
    public const int GetCurrentUser                        = StartUsers + OffsetGet + 1;
    public const int GetCurrentUserDetails                 = StartUsers + OffsetGet + 2;
    public const int GetUser                               = StartUsers + OffsetGet;
    public const int ListUsers                             = StartUsers + OffsetList;
    public const int RegisterUser                          = StartUsers + OffsetCreate + 1;
    public const int SeedTestUsers                         = StartUsers + OffsetSeedTest;
    public const int UpdateUser                            = StartUsers + OffsetUpdate;
    #endregion

    #region Iso3166Countries
    internal const int StartIso3166Countries               = StartUsers + OffsetEntity;
    public const int ListIso3166Countries                  = StartIso3166Countries + OffsetList;
    public const int SeedIso3166Countries                  = StartIso3166Countries + OffsetSeed;
    #endregion

    #region Processes
    internal const int StartProcesses                      = StartIso3166Countries + OffsetEntity;
    public const int GetProcess                            = StartProcesses + OffsetGet;
    public const int ListProcesses                         = StartProcesses + OffsetList;
    #endregion

    #region UserIdentities
    internal const int StartUserIdentities                 = StartProcesses + OffsetEntity;
    #endregion

    #region Roles
    internal const int StartRoles                          = StartUserIdentities + OffsetEntity;
    public const int CreateRole                            = StartRoles + OffsetCreate;
    public const int DeleteRole                            = StartRoles + OffsetDelete;
    public const int GetRole                               = StartRoles + OffsetGet;
    public const int ListRoles                             = StartRoles + OffsetList;
    public const int SeedRoles                             = StartRoles + OffsetSeed;
    public const int UpdateRole                            = StartRoles + OffsetUpdate;
    #endregion

    #region RolePermissions
    internal const int StartRolePermissions                = StartRoles + OffsetEntity;
    public const int AddRolePermission                     = StartRolePermissions + OffsetCreate;
    public const int RemoveRolePermission                  = StartRolePermissions + OffsetDelete;
    #endregion

    #region UserRoles
    internal const int StartUserRoles                      = StartRolePermissions + OffsetEntity;
    public const int AddUserRole                           = StartUserRoles + OffsetCreate;
    public const int RemoveUserRole                        = StartUserRoles + OffsetDelete;
    public const int SeedAdministrator                     = StartUserRoles + OffsetSeed;
    #endregion

    #region UserPermissions
    internal const int StartUserPermissions                = StartUserRoles + OffsetEntity;
    public const int AddUserPermission                     = StartUserPermissions + OffsetCreate;
    public const int RemoveUserPermission                  = StartUserPermissions + OffsetDelete;
    #endregion

    #region People
    internal const int StartPeople                         = StartUserPermissions + OffsetEntity;
    public const int CreatePerson                          = StartPeople + OffsetCreate;
    public const int DeletePerson                          = StartPeople + OffsetDelete;
    public const int GetPerson                             = StartPeople + OffsetGet;
    public const int ListPeople                            = StartPeople + OffsetList;
    public const int SyncPersonFromLogin                   = StartPeople + OffsetUpdate + 2;
    public const int UpdateContactDetails                  = StartPeople + OffsetUpdate + 1;
    public const int UpdatePerson                          = StartPeople + OffsetUpdate;
    #endregion

    #region EmailAddresses
    internal const int StartEmailAddresses                 = StartPeople + OffsetEntity;
    #endregion

    #region PhoneNumbers
    internal const int StartPhoneNumbers                   = StartEmailAddresses + OffsetEntity;
    #endregion

    #region IanaTimeZones
    internal const int StartIanaTimeZones                  = StartPhoneNumbers + OffsetEntity;
    public const int ListIanaTimeZones                     = StartIanaTimeZones + OffsetList;
    public const int SeedIanaTimeZones                     = StartIanaTimeZones + OffsetSeed;
    #endregion

    #region CldrLocales
    internal const int StartCldrLocales                    = StartIanaTimeZones + OffsetEntity;
    public const int ListCldrLocales                       = StartCldrLocales + OffsetList;
    #endregion

    #region UserAppearances
    internal const int StartUserAppearances                = StartCldrLocales + OffsetEntity;
    public const int UpdateUserAppearance                  = StartUserAppearances + OffsetUpdate;
    #endregion

    #region UserListPreferences
    internal const int StartUserListPreferences            = StartUserAppearances + OffsetEntity;
    public const int ResetUserPreferences                  = StartUserListPreferences + OffsetDelete;
    public const int UpdateUserListPreferences             = StartUserListPreferences + OffsetUpdate;
    #endregion

    #region SystemStatuses
    internal const int StartSystemStatuses                 = StartUserListPreferences + OffsetEntity;
    public const int UpdateSystemStatus                    = StartSystemStatuses + OffsetUpdate;
    #endregion

    #region Offsets
    internal const int OffsetNonEntities                   = 1000000;
    internal const int OffsetEntity                        = 1000;
    internal const int OffsetCreate                        = 10;
    internal const int OffsetDelete                        = 20;
    internal const int OffsetGet                           = 30;
    internal const int OffsetList                          = 40;
    internal const int OffsetPatch                         = 50;
    internal const int OffsetSeed                          = 60;
    internal const int OffsetSeedTest                      = 70;
    internal const int OffsetUpdate                        = 80;
    #endregion
#pragma warning restore format
}
