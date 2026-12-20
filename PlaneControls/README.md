# PlaneControls

Three add-in document controls: `attitude-indicator` (Pitch, Roll), `compass` (Heading), and `pfd` (Pitch, Roll, Heading, Airspeed, Altitude, VerticalSpeed). Angles use signed degrees; the compass and PFD rotate their compass cards from the Heading input and display it modulo 360, with north at 0 and east at 90 degrees. Pitch movement is visually limited to plus/minus 90 degrees; the numeric readout remains unmodified. Airspeed, altitude, and vertical speed use the caller's units. These illustrations are not certified flight instruments.

Each input defaults to direct zero. In Details, select a numeric Variable Manager property (integer or double, including struct/vector fields) or edit the direct fallback. Missing, invalid, nonnumeric or non-finite variables display the fallback and a status. Invalid direct entries are reported in Details and leave the last valid value unchanged. Variable changes are observed while the document item is attached.

The attitude display includes pitch graduations, a fixed aircraft reference and bank marks. Compass cards include ten-degree graduations and keep their labels upright as the heading changes. The PFD combines these indicators with separate airspeed, altitude and vertical-speed readouts.

The MAUI document inspector can preview all three saved instrument kinds using a scalable graphics display and the shared variable store. Opening a supported document loads its variables; changes in the MAUI Variables tab affect previews in memory but are not saved. The preview does not apply saved base appearance or edit instrument settings. Missing sources report a status and use the saved direct fallback. The preview is an illustration, not a certified flight instrument.

## Test API

Construct `AttitudeViewModel`, `CompassViewModel`, or `PfdViewModel` with an `IVariableHandler`. Direct numeric properties are writable; `Value("Pitch")` (and the other named inputs) exposes `Direct`, `Effective`, `DirectText`, and `Source.PropertyName`/`Source.Status`. `Bindings` also includes the instrument input bindings. Call `OnDocumentItemReattached`/`OnDocumentItemDetached` as the host does and pump the creating WPF dispatcher to observe background changes. `SaveDocumentData`, `LoadDocumentData`, `Copy`, and `GetPropertyReferences` use the normal document APIs. `FlightDisplay`, `FlightDocumentView`, and `FlightDetails` are WPF controls and require an STA dispatcher.
