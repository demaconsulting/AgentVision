### DaemonEndpoint

#### Verification Approach

`DaemonEndpoint` is verified with unit tests defined in `DaemonEndpointTests.cs`. The tests construct endpoints with
chosen user names, instance names, and state folders, and use temporary folders for the lock file; they never touch the
daemon of a real user. The environment variable tests save and restore `AGENTVISION_INSTANCE`, and they all live in one
test class so that they never run at the same time as each other. The socket test writes a file in the temporary folder
under the socket name of a unique endpoint and removes it afterwards.

#### Test Environment

N/A - standard test environment. The tests create and delete temporary folders.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Two users get two names, one user always the same name, and every name is short and made of safe characters.
- An instance name changes the pipe, lock, and log names; invalid names are rejected; the environment variable selects
  an instance, and an invalid value is reported.
- The probe sees a held lock and a released lock, and never creates the lock file; only a sharing or lock violation is
  taken for a running daemon.
- A second attempt to take a held lock fails; the state folder is created; a leftover socket file is removed on Unix.

#### Test Scenarios

**DaemonEndpoint_Constructor_DifferentUsers_DifferentPipeNames** and
**DaemonEndpoint_Constructor_SameUser_SamePipeName**: Two users get different names that carry the user; one user gets
the same name twice. Each scenario is tested by the test of the same name.

**DaemonEndpoint_Constructor_UnsafeUserName_SanitizedAndStillUnique**: User names that differ only in the characters
that are replaced (`a b`, `a_b`, `DOM\user`) give three different names made of safe characters. This scenario is tested
by `DaemonEndpoint_Constructor_UnsafeUserName_SanitizedAndStillUnique`.

**DaemonEndpoint_Constructor_LongUserAndInstance_NameStaysShort**: A 200 character user name and a 32 character instance
give a name of at most 80 characters. This scenario is tested by
`DaemonEndpoint_Constructor_LongUserAndInstance_NameStaysShort`.

**DaemonEndpoint_Constructor_Instance_AppendedToEveryName**: An instance appears in the pipe, lock, and log names.
**DaemonEndpoint_Constructor_InvalidInstance_ThrowsArgumentException** and
**DaemonEndpoint_Constructor_LongestInstance_Accepted**: empty, blank, too long, and unsafe names are rejected, and 32
characters are accepted. Each scenario is tested by the test of the same name.

**DaemonEndpoint_Default_InstanceVariable_SelectsInstance** and
**DaemonEndpoint_Default_InvalidInstanceVariable_ThrowsArgumentException**: The environment variable selects the
instance, a blank value and an unset variable select none, and an invalid value is reported. Each scenario is tested by
the test of the same name.

**DaemonEndpoint_Paths_StateFolder_ContainLockAndLogFiles** and
**DaemonEndpoint_Constructor_EmptyStateFolderOrUser_ThrowsArgumentException**: The lock and log files are in the state
folder, the default folder is the `AgentVision` folder of the user, and empty values are rejected. Each scenario is
tested by the test of the same name.

**DaemonEndpoint_IsDaemonLockHeld_NoFile_FalseAndCreatesNothing**: Without a lock file the probe says no and leaves no
file. This scenario is tested by `DaemonEndpoint_IsDaemonLockHeld_NoFile_FalseAndCreatesNothing`.

**DaemonEndpoint_IsDaemonLockHeld_HeldThenReleased_TrueThenFalse**: While the test holds the lock the probe says yes;
after release it says no although the file remains. This scenario is tested by
`DaemonEndpoint_IsDaemonLockHeld_HeldThenReleased_TrueThenFalse`.

**DaemonEndpoint_IsSharingViolation_PlatformCodes_OnlySharingIsRecognized**: The error codes of a sharing or lock
violation of the platform (32 and 33 on Windows; 11 and 35 on Unix) are recognized and other codes are not, which is
what keeps an unrelated I/O failure of the lock file (a name that is too long, a device error) from being reported as a
running daemon by `IsDaemonLockHeld` and `TryAcquireLock`; the classifier is tested directly because no portable file
produces such a failure on demand. This scenario is tested by the test of the same name.

**DaemonEndpoint_TryAcquireLock_AlreadyHeld_ReturnsNullAndFolderIsCreated**: A second attempt fails while the first
holder lives, and a missing state folder is created. This scenario is tested by
`DaemonEndpoint_TryAcquireLock_AlreadyHeld_ReturnsNullAndFolderIsCreated`.

**DaemonEndpoint_RemoveStaleSocket_OwnedLock_RemovesLeftoverFileOnUnix** and
**DaemonEndpoint_RemoveStaleSocket_NullLock_ThrowsArgumentNullException**: With the lock, a leftover socket file is
removed on Unix and nothing happens on Windows; without the proof of the lock the call is refused. Each scenario is
tested by the test of the same name.
