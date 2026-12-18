# Validation

For this source snapshot, all five library outputs (four commands plus the Stud Holes engine) compiled successfully against the locally installed HiCAD 2026 SDK with compiler warnings treated as errors. No model command was invoked during repository preparation.

This confirms source/API compatibility at compilation time. It does not establish end-to-end behavior in another installation, ribbon recognition in every user profile, geometry accuracy for all inputs or successful rollback in every native model state.

The installer provides a `-Preview` mode to validate its plan without writing into the installation or user profile. After installation, verify all four buttons on a disposable drawing:

- Select Geometric Equals: a known identical pair and a clearly different part.
- Stud Holes: a supported contact, an unsupported contact and cancel-before-run.
- Open Seperate Drawing: first-run folder selection, a known match and a missing file.
- Bulk Attribute Editor: preview exclusions, one deliberate attribute change and Undo.

Earlier development projects contain additional controlled tests, but their historical counts are not presented as tests rerun for this repository.
