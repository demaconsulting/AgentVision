### DaemonProtocol

#### Verification Approach

`DaemonProtocol` is verified with unit tests defined in `DaemonProtocolTests.cs`. The tests write and read messages as
text and run the line framing on memory streams, so no pipe is involved. Requests of every command are produced as test
data; the culture test switches the current culture to one that writes decimals with a comma and restores it.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Every request and every response payload survives its JSON line unchanged, and the line has no line feed.
- Malformed input (empty, not JSON, not an object, a missing or mistyped envelope, members of the wrong type) is a
  protocol exception, and unknown members are ignored.
- A request of another version is read as its envelope only, except ping and shutdown, which are read in full.
- Numbers use a point whatever the culture.
- A line of exactly 65536 bytes is read, a longer one is refused, and a line with a line feed cannot be written.

#### Test Scenarios

**DaemonProtocol_ParseRequest_SerializedRequest_RoundTrips**: A request of each of the six commands, with the options it
uses (including a path with quotes, a snap with fractions, a factor, and a grid size, and a snap with cells, a maximum
size, and the grid), is written and read back equal. This scenario is tested by the test of the same name.

**DaemonProtocol_Serialize_Request_UsesDocumentedNames**: The line has `v` (3), `cmd`, `camera`, `captureWidth`,
`captureHeight`, `fps`, and `warmupMs`, has no `width` or `height`, and leaves out the members that are null. This
scenario is tested by `DaemonProtocol_Serialize_Request_UsesDocumentedNames`.

**DaemonProtocol_Serialize_SnapOutputMembers_UseDocumentedNames**: A snap request with cells, a maximum size, the grid,
and a grid size has `cells`, `maxSize`, `grid`, and `gridSize`, and none of `crop`, `region`, and `scale`; the answer
has `sourceWidth`, `sourceHeight`, and `region` as an object, and no `requestedFormat`. This scenario is tested by
`DaemonProtocol_Serialize_SnapOutputMembers_UseDocumentedNames`.

**DaemonProtocol_ParseResponse_EveryPayload_RoundTrips**: Responses with a ping, status, open, close, snap (with and
without a requested format, with the frame size and the region), and error payload are written and read back. This
scenario is tested by
`DaemonProtocol_ParseResponse_EveryPayload_RoundTrips`.

**DaemonProtocol_DaemonError_EveryKind_RoundTripsAndUnknownIsInternal**: Every kind maps to its camel-case text and
back; an unknown text and a number are internal errors. This scenario is tested by
`DaemonProtocol_DaemonError_EveryKind_RoundTripsAndUnknownIsInternal`.

**DaemonProtocol_ParseRequest_Malformed_ThrowsProtocolException**: Thirteen malformed lines each give a protocol
exception. This scenario is tested by `DaemonProtocol_ParseRequest_Malformed_ThrowsProtocolException`.
**DaemonProtocol_ParseResponse_Malformed_ThrowsProtocolException**: An empty line, text that is not JSON, and a response
with a mistyped member are refused. This scenario is tested by the test of the same name.

**DaemonProtocol_ParseRequest_UnknownMembers_AreIgnored**: A request with members from the future is read. This scenario
is tested by `DaemonProtocol_ParseRequest_UnknownMembers_AreIgnored`.

**DaemonProtocol_ParseRequest_OtherVersion_KeepsOnlyEnvelope**: A version 1 open with the former `width` and `height`
members is read as its envelope only, with no capture size. This scenario is tested by
`DaemonProtocol_ParseRequest_OtherVersion_KeepsOnlyEnvelope`.

**DaemonProtocol_ProtocolVersion_IsThree**: The protocol version is 3, and a new request and a new response carry it.
This scenario is tested by `DaemonProtocol_ProtocolVersion_IsThree`.

**DaemonProtocol_ParseRequest_ExemptCommandAtOtherVersion_IsParsed**: Ping and shutdown at version 99 are read in full.
**DaemonProtocol_TryReadEnvelope_ValidAndInvalidLines_ReportsVersionAndOk**: The envelope of a response with an unknown
payload is read, and invalid lines are refused. Each scenario is tested by the test of the same name.

**DaemonProtocol_ParseEnvelope_AnyLetterCase_IsAcceptedLikeThePayload**: A request with `V`, `CMD`, and `Camera`, a
response with `V` and `Ok`, and a bare envelope with `V` and `OK` are all read, and the payload member agrees with the
envelope. This scenario is tested by the test of the same name.

**DaemonProtocol_Serialize_CommaCulture_FramesPerSecondUsesPoint**: Under a culture that writes `29,97`, the line has
`29.97` and a line with `29.97` is read as that number. This scenario is tested by the test of the same name.

**DaemonProtocol_WriteAndReadLine_Text_RoundTripsOnStream**: A line with non-ASCII characters is written with one line
feed and read back. **DaemonProtocol_ReadLine_VariousStreams_ReadsFirstLineOnly**: Only the first line is read, a
carriage return is dropped, an unterminated line is returned, and an empty stream gives nothing. Each scenario is tested
by the test of the same name.

**DaemonProtocol_ReadLine_AtAndAboveLimit_AcceptsLimitAndRejectsMore**: A line of 65536 bytes is read; 65537 bytes, and
a line three times as long, are refused with a message that names the limit.
**DaemonProtocol_WriteLine_TooLongOrWithLineFeed_ThrowsProtocolException**: Neither a too long line nor one with a line
feed is written. Each scenario is tested by the test of the same name.

**DaemonProtocol_Serialize_NullArguments_ThrowsArgumentNullException**: Null requests, responses, and lines are
rejected. This scenario is tested by the test of the same name.

**DaemonProtocol_ParseResponse_IncompleteEnvelope_ThrowsProtocolException** and
**DaemonProtocol_ParseResponse_MinimalEnvelope_IsAccepted**: A response without `v`, without `ok`, with either of the
wrong type, a failure without an error, an array, `null`, and a response that describes a format with no size are
refused with a protocol exception; a bare success and a failure with its error are accepted. Each scenario is tested by
the test of the same name.

**DaemonProtocol_ParseResponse_EveryPayload_RoundTrips**: Every payload kind is serialized and read again; the full
payload records are compared, including every camera of a status and every closed camera, and the serialization of the
read response is identical to the line that was read. This scenario is tested by the test of the same name.

**DaemonProtocol_DaemonError_EveryKind_RoundTripsAndUnknownIsInternal**: Every kind round-trips by its name; an unknown
name, the number of every defined kind, a list of names, and an empty text are internal errors. This scenario is tested
by the test of the same name.

**DaemonProtocol_ProtocolVersion_IsThree**: The version of the library, of a new request, and of a new response is 3.
**DaemonProtocol_Serialize_SnapOutputMembers_UseDocumentedNames**: The files of a snap, the frames, and the answer use
the documented member names, and the members that are not set are absent.
**DaemonProtocol_ParseRequest_SerializedRequest_RoundTrips** and
**DaemonProtocol_ParseResponse_EveryPayload_RoundTrips**: requests with one, two, and no output list and answers with
one and with several files round-trip to the same line. Each scenario is tested by the test of the same name.
