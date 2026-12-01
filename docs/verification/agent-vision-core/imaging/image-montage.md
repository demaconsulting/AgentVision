### ImageMontage

#### Verification Approach

`ImageMontage` is verified with unit tests defined in `ImageMontageTests.cs`, and through the Imaging, Capture, and
Daemon subsystems. The layout is a pure function of the tile sizes, so it is tested exactly, with no pixels. The
composed picture is tested with synthetic one-color tiles through the real CanvasNet, by reading pixels away from the
labels and at the corner of a tile where the label plate lies. Nothing depends on a camera, a font of the machine (the
font is bundled), or a clock.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- One tile gives one column, 2 tiles two columns, 3 and 4 tiles a 2x2 grid, 5 tiles three columns, and tiles never
  overlap or leave the picture.
- A maximum size is the exact longest side of the picture, a factor halves it, no scale limits the longest side to 1920,
  nothing is enlarged, and the picture never exceeds 8192 pixels.
- A tile that is smaller than its cell keeps its aspect ratio and is centered.
- A composed picture has the size of the layout, each tile has its own level, a label plate darkens the corner of a
  light tile, and the brightness is the one of the picture before the labels.
- A very long label is shortened, an empty list of tiles is refused, and a null list is rejected.

#### Test Scenarios

**ImageMontage_ComputeLayout_Count_ArrangesInNearlySquareGrid**: 1, 2, 3, 4, 5, and 9 equal tiles give the columns and
rows above, with no overlap. This scenario is tested by `ImageMontage_ComputeLayout_Count_ArrangesInNearlySquareGrid`.

**ImageMontage_ComputeLayout_Scale_ShapesTheWholePictureAndNeverEnlarges**: Two 1920x1080 tiles with the default, a
maximum of 600, a factor of one half, and a maximum above the natural size. This scenario is tested by
`ImageMontage_ComputeLayout_Scale_ShapesTheWholePictureAndNeverEnlarges`.

**ImageMontage_ComputeLayout_ManyLargeTiles_NeverExceedsImagingLimit**: Three 4K tiles at a factor of one stay within
8192 pixels. This scenario is tested by `ImageMontage_ComputeLayout_ManyLargeTiles_NeverExceedsImagingLimit`.

**ImageMontage_ComputeLayout_SmallerTile_KeepsAspectAndIsCentered**: A square tile beside a wide one sits in the middle
of a cell of the width of the wide one. This scenario is tested by
`ImageMontage_ComputeLayout_SmallerTile_KeepsAspectAndIsCentered`.

**ImageMontage_Compose_TwoTiles_PaintsTilesAndLabels**: A dark and a light tile are composed; the levels, the plate at
the corner of the light tile, and the brightness are checked. This scenario is tested by
`ImageMontage_Compose_TwoTiles_PaintsTilesAndLabels`.

**ImageMontage_Compose_LongLabelAndNoTiles_ShortensAndRefuses**: A label of 200 letters on a small tile is composed
without leaving the tile, and an empty or null list is refused. This scenario is tested by
`ImageMontage_Compose_LongLabelAndNoTiles_ShortensAndRefuses`.

**ImageMontage_Compose_NullTileImageOrLabel_ThrowsArgumentNull**: A null tile, a tile without a picture, and a tile
without a label are each refused with an argument-null exception and not a null reference. This scenario is tested by
`ImageMontage_Compose_NullTileImageOrLabel_ThrowsArgumentNull`.
