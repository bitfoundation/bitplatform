// Every BitIconName bit BlazorUI's components draw on their own, with nothing an app names: their default icon
// parameters (BitIconInfo.From(XIcon, XIconName ?? "Cancel")), the icons they choose by state (a persona's presence, a
// file's type, a message's color, a step's state) and the glyph classes they write (bit-icon--CheckMark). Each icon set's
// update script fails on one it does not draw, so an app on bit-icons="<set>" never sees a Fabric MDL2 glyph among the
// components' own. The glyph subsets of the core, the Extras and the AI package (fabric.mdl2.bit.blazoui*.scss) are read
// beside this list, and BitIconSetsTests checks it against the components' sources.
export const componentIcons = [
    // Bit.BlazorUI.
    'Accept', 'Add', 'Airplane', 'Blocked2', 'CalendarMirrored', 'Cancel', 'CheckMark', 'ChevronDown', 'ChevronDownSmall',
    'ChevronLeft', 'ChevronRight', 'ChevronRightEnd6', 'ChevronUp', 'ChromeBackMirrored', 'Clear', 'Clock', 'CloudUpload',
    'Completed', 'Contact', 'Delete', 'DoubleChevronUp', 'Edit', 'ErrorBadge', 'ExcelDocument', 'Eyedropper', 'FavoriteStar',
    'FavoriteStarFill', 'FileCode', 'FileImage', 'GotoToday', 'GripperBarVertical', 'Help', 'Hide3', 'Info', 'More',
    'MusicInCollection', 'PDF', 'Page', 'Pause', 'Photo2', 'Play', 'PowerPointDocument', 'Refresh', 'Search', 'Sort',
    'StatusCircleInner', 'TextDocument', 'Up', 'Video', 'View', 'Warning', 'WarningSolid', 'WordDocument', 'ZipFolder',
    // Bit.BlazorUI.Extras.
    'BulletedList', 'ChromeClose', 'ClearFilter', 'ClearNight', 'ColumnOptions', 'ColumnRightTwoThirds', 'Copy', 'Cut',
    'FabricFolder', 'FabricNewFolder', 'Filter', 'MoveToFolder', 'Paste', 'Rename', 'Ringer', 'Sunny', 'Tiles', 'Upload',
    // Bit.BlazorUI.AI.
    'Attach', 'AutoEnhanceOn', 'BackToWindow', 'Code', 'Dislike', 'DislikeSolid', 'Down', 'Download', 'FullScreen', 'Glimmer',
    'Lightbulb', 'Like', 'LikeSolid', 'MapLayers', 'Microphone', 'ReadOutLoud', 'Repair', 'Send', 'StopSolid',
];
