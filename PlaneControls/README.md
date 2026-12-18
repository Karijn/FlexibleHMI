# PlaneControls

Three add-in document controls: `attitude-indicator` (Pitch, Roll), `compass` (Heading), and `pfd` (Pitch, Roll, Heading, Airspeed, Altitude, VerticalSpeed). Angles use signed degrees; heading is displayed modulo 360. Pitch movement is visually limited to plus/minus 90 degrees; the numeric readout remains unmodified. Airspeed, altitude, and vertical speed use the caller's units. These illustrations are not certified flight instruments.

Each input defaults to direct zero. In Details, select a numeric Variable Manager property (integer or double, including struct/vector fields) or edit the direct fallback. Missing, invalid, nonnumeric or non-finite variables display the fallback and a status. Variable changes are observed while the document item is attached.

## Test API

Construct `AttitudeViewModel`, `CompassViewModel`, or `PfdViewModel` with an `IVariableHandler`. Direct numeric properties are writable; `Value("Pitch")` (and the other named inputs) exposes `Direct`, `Effective`, `DirectText`, and `Source.PropertyName`/`Source.Status`. `Bindings` also includes the instrument input bindings. Call `OnDocumentItemReattached`/`OnDocumentItemDetached` as the host does and pump the creating WPF dispatcher to observe background changes. `SaveDocumentData`, `LoadDocumentData`, `Copy`, and `GetPropertyReferences` use the normal document APIs. `FlightDisplay`, `FlightDocumentView`, and `FlightDetails` are WPF controls and require an STA dispatcher.
