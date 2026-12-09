# Icon assets

Keep the exported Figma SVGs here as the editable source. They are tracked in Git so the source files and their revision history are backed up with the project. Both Debug and Release builds embed all `*.svg` files in the EXE; users do not need this folder alongside a deployed application. Replace an SVG, commit the source change, and rebuild to update the EXE.

The app's icon map is in `UiControls.cs`, and `SvgIconRenderer.cs` renders the embedded assets without an external SVG library.

`minimize.svg` and `maximize.svg` are embedded for a future custom title bar. Windows currently draws the native title bar buttons.
