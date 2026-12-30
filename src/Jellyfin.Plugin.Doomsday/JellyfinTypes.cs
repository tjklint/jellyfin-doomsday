// Types that moved between Jellyfin releases, under one name for every build.
#if JELLYFIN_10_10
global using JellyfinUser = Jellyfin.Data.Entities.User;
global using PermissionKind = Jellyfin.Data.Enums.PermissionKind;
global using JellyfinSortOrder = Jellyfin.Data.Enums.SortOrder;
#else
global using JellyfinUser = Jellyfin.Database.Implementations.Entities.User;
global using PermissionKind = Jellyfin.Database.Implementations.Enums.PermissionKind;
global using JellyfinSortOrder = Jellyfin.Database.Implementations.Enums.SortOrder;
#endif
