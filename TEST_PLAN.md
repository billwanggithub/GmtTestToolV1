# Test Plan: GmtTestTool Hardware Testing Application

## Document Information
- **Project**: GmtTestTool (WPF .NET 9.0 Hardware Testing Application)
- **Version**: 1.0
- **Date**: 2026-01-15
- **Author**: Development Team

## 1. Executive Summary

This test plan outlines a comprehensive testing strategy for the GmtTestTool application, a WPF-based microcontroller register testing tool. The plan addresses the current lack of automated testing infrastructure and establishes a foundation for reliable, maintainable software development.

**Current State**: No automated testing infrastructure exists. Manual UI testing is performed through dedicated test windows (RegisterTestView, I2cTestView, etc.).

**Goal**: Implement automated testing covering unit tests (80-85%), integration tests (10-15%), and establish CI/CD testing workflows.

## 2. Test Objectives

- **Reliability**: Ensure hardware communication protocols work correctly under various conditions
- **Stability**: Prevent regressions in register/field operations and data integrity
- **Maintainability**: Enable safe refactoring of complex chip definitions and MVVM architecture
- **User Experience**: Validate UI workflows for manual testing scenarios
- **Quality Assurance**: Provide automated validation for critical business logic

## 3. Test Scope

### In Scope
- ✅ Service layer business logic (HardwareControlService, ChipDefinitionLoader, FirmwareUpdateService)
- ✅ ViewModel MVVM logic (RegisterTestViewModel, protocol-specific ViewModels)
- ✅ Model validation and field calculations (ChipModel, RegisterModel, FieldModel)
- ✅ JSON chip definition parsing and validation
- ✅ Mock hardware communication workflows
- ✅ Error handling and edge cases
- ✅ Dependency injection container setup and service resolution

### Out of Scope (Future Phases)
- ❌ Real hardware device testing (requires dedicated lab environment)
- ❌ UI visual regression testing (WinAppDriver implementation)
- ❌ Performance/load testing (future optimization phase)
- ❌ Cross-platform compatibility testing (Windows-only WPF application)
- ❌ Security penetration testing (not applicable for this application type)

## 4. Test Strategy

### Testing Pyramid Approach

```
┌─────────────────────────────────┐
│     Manual Hardware Tests       │ ← Real devices (lab environment)
│     (I2cTestView, UartTestView) │
├─────────────────────────────────┤
│   Integration Tests (10-15%)    │ ← Full workflows with mocks
│   (Service + ViewModel layers)  │
├─────────────────────────────────┤
│   Unit Tests (80-85%)           │ ← Isolated components
│   (Services, ViewModels, Utils) │
└─────────────────────────────────┘
```

### Test Data Strategy
- **Embedded JSON Resources**: Utilize actual chip definition files from `chips/` folder
- **Synthetic Data**: Generate edge cases (invalid JSON, boundary values, malformed data)
- **Mock Responses**: Simulate hardware responses for success/failure scenarios
- **Parameterized Tests**: Cover multiple input combinations systematically

### Risk-Based Testing
- **High Risk**: Hardware communication protocols, register value calculations
- **Medium Risk**: UI data binding, async operations, error propagation
- **Low Risk**: Utility functions, data conversions

## 5. Test Types & Coverage Targets

### Unit Tests (Primary Focus - 80-85% of test effort)
| Component Category | Coverage Target | Key Test Scenarios |
|-------------------|----------------|-------------------|
| **Services** | 85% | Protocol creation, hardware abstraction, validation logic |
| **ViewModels** | 80% | Command execution, property changes, data binding validation |
| **Models** | 90% | Field calculations, value conversions, CRC computations |
| **Utilities** | 95% | Parsing logic, helper functions, converters, formatters |

### Integration Tests (Secondary Focus - 10-15% of test effort)
| Integration Point | Test Scenarios |
|------------------|----------------|
| **Chip Loading Pipeline** | JSON → Models → ViewModels → UI binding |
| **Hardware Communication** | ViewModel → Service → Transport Layer → Mock Hardware |
| **UI Data Flow** | ViewModel properties ↔ WPF controls ↔ user interactions |
| **Dependency Injection** | Service registration → resolution → injection validation |

### Manual Testing (Current Practice - To Be Augmented)
- **Hardware Validation**: Using existing test windows for real device testing
- **UI Workflow Testing**: Critical user journeys through the application
- **Cross-Protocol Testing**: Verifying interactions between different communication protocols

## 6. Test Environment Setup

### Development Environment Requirements

#### Required NuGet Packages (Add to GmtTestTool.csproj)
```xml
<PackageReference Include="xUnit" Version="2.8.1" />
<PackageReference Include="xUnit.Runner.VisualStudio" Version="2.8.1" />
<PackageReference Include="Moq" Version="4.20.70" />
<PackageReference Include="FluentAssertions" Version="6.12.0" />
<PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.10.0" />
<PackageReference Include="coverlet.collector" Version="6.0.0" />
```

#### Optional Packages (Consider Adding Later)
```xml
<!-- For advanced mocking scenarios -->
<PackageReference Include="AutoFixture" Version="4.18.1" />
<PackageReference Include="AutoFixture.AutoMoq" Version="4.18.1" />

<!-- For UI testing (future phase) -->
<PackageReference Include="Microsoft.TestPlatform" Version="17.10.0" />
```

### Project Structure
```
GmtTestTool.Tests/
├── GmtTestTool.Tests.csproj
├── UnitTests/
│   ├── Services/
│   │   ├── HardwareControlServiceTests.cs
│   │   ├── ChipDefinitionLoaderTests.cs
│   │   ├── FirmwareUpdateServiceTests.cs
│   │   └── UsbDeviceManagerTests.cs
│   ├── ViewModels/
│   │   ├── RegisterTestViewModelTests.cs
│   │   ├── I2cTestViewModelTests.cs
│   │   ├── UartTestViewModelTests.cs
│   │   └── MainViewModelTests.cs
│   ├── Models/
│   │   ├── ChipModelTests.cs
│   │   ├── RegisterModelTests.cs
│   │   └── FieldModelTests.cs
│   └── Utilities/
│       ├── JsonParserTests.cs
│       ├── CrcHelperTests.cs
│       └── ConvertersTests.cs
├── IntegrationTests/
│   ├── ChipLoadingWorkflowTests.cs
│   ├── HardwareCommunicationTests.cs
│   └── UiDataBindingTests.cs
├── TestHelpers/
│   ├── TestDataBuilder.cs
│   ├── MockServiceFactory.cs
│   └── AsyncAssertionHelper.cs
└── TestData/
    ├── ChipDefinitions/
    │   ├── ValidChip.json
    │   ├── InvalidChip.json
    │   ├── EdgeCaseChip.json
    │   └── MalformedChip.json
    ├── MockResponses/
    │   ├── HardwareResponses.json
    │   └── ErrorScenarios.json
    └── ExpectedResults/
        ├── RegisterCalculations.json
        └── FieldMappings.json
```

### Test Configuration

#### xUnit Configuration (xunit.runner.json)
```json
{
  "parallelizeAssembly": true,
  "parallelizeTestCollections": false,
  "maxParallelThreads": 4,
  "longRunningTestSeconds": 30
}
```

#### Test Categories
```csharp
// Test categories for selective execution
[TestCategory("Unit")]
[TestCategory("Integration")]
[TestCategory("Slow")] // For long-running hardware simulation tests
[TestCategory("Hardware")] // For tests requiring hardware mocks
```

## 7. Test Implementation Plan

### Phase 1: Infrastructure Setup (1 week)

#### Week 1 Tasks:
1. **Create Test Project**
   - Add xUnit test project: `dotnet new xunit -n GmtTestTool.Tests`
   - Configure project references and dependencies
   - Set up test data management (embedded resources)

2. **Establish Testing Framework**
   - Configure xUnit runners and test discovery
   - Set up code coverage tools (coverlet)
   - Create base test classes and helper utilities

3. **Test Data Management**
   - Extract and organize test data from existing chip definitions
   - Create test data builders for complex object graphs
   - Set up mock response scenarios

### Phase 2: Core Services Testing (2 weeks)

#### Week 2-3 Tasks:
1. **HardwareControlService Tests**
```csharp
[Fact]
public void CreateProtocolService_WithValidProtocol_ReturnsCorrectService()
{
    // Arrange
    var service = new HardwareControlService(_mockLogger.Object);

    // Act
    var hardwareInterface = service.CreateProtocolService(ProtocolType.I2C);

    // Assert
    hardwareInterface.Should().NotBeNull();
    hardwareInterface.Should().BeOfType<I2cOverHidService>();
}

[Fact]
public async Task CreateProtocolService_WithMockFlag_ReturnsMockService()
{
    // Arrange
    var service = new HardwareControlService(_mockLogger.Object);

    // Act
    var hardwareInterface = service.CreateProtocolService(ProtocolType.I2C, useMock: true);

    // Assert
    hardwareInterface.Should().BeOfType<MockHardwareService>();
    await hardwareInterface.ConnectAsync();
    hardwareInterface.IsConnected.Should().BeTrue();
}
```

2. **ChipDefinitionLoader Tests**
   - JSON parsing validation
   - Model creation and hierarchy building
   - Error handling for malformed JSON

3. **FirmwareUpdateService Tests**
   - Update validation logic
   - Version comparison algorithms
   - Error recovery scenarios

### Phase 3: ViewModel Testing (2 weeks)

#### Week 4-5 Tasks:
1. **RegisterTestViewModel Tests**
```csharp
[Fact]
public async Task AddTestFieldByAddressAndName_WithValidField_AddsToCollection()
{
    // Arrange
    var vm = new RegisterTestViewModel(_mockLogger.Object, _mockMessenger.Object);
    var mockTree = CreateMockRegisterTree();

    // Act
    vm.AddTestFieldByAddressAndName(mockTree, 0x1000, "Control_Enable");

    // Assert
    vm.TestItems.Should().HaveCount(1);
    vm.TestItems[0].DisplayName.Should().Be("Control_Enable");
}
```

2. **Protocol-Specific ViewModel Tests**
   - I2C configuration and communication
   - UART parameter validation
   - PWM signal generation logic

3. **MainViewModel Tests**
   - Application state management
   - Window coordination logic
   - Child window lifecycle management

### Phase 4: Integration & Edge Cases (1 week)

#### Week 6 Tasks:
1. **Full Workflow Integration Tests**
   - Complete chip loading pipeline
   - End-to-end hardware communication
   - UI data binding validation

2. **Edge Case Testing**
   - Boundary value testing for register ranges
   - Error propagation through layers
   - Concurrent operation handling

3. **Performance and Reliability**
   - Memory leak detection
   - Async operation timeout handling
   - Resource cleanup validation

## 8. Test Execution & Automation

### Local Development Workflow

#### Running Tests
```bash
# Run all tests
dotnet test

# Run with detailed output
dotnet test --verbosity normal

# Run specific test class
dotnet test --filter "HardwareControlServiceTests"

# Run tests by category
dotnet test --filter "Category=Unit"

# Run with coverage report
dotnet test --collect:"XPlat Code Coverage"
```

#### Debugging Tests
```bash
# Run single test method
dotnet test --filter "TestMethodName"

# Run tests in debug mode
dotnet test --logger "console;verbosity=detailed"

# Generate coverage report
dotnet test --collect:"XPlat Code Coverage" --results-directory ./coverage
```

### CI/CD Integration

#### GitHub Actions Workflow (.github/workflows/tests.yml)
```yaml
name: Tests
on:
  push:
    branches: [ main, develop ]
  pull_request:
    branches: [ main, develop ]

jobs:
  test:
    runs-on: windows-latest
    strategy:
      matrix:
        dotnet-version: [ '9.0.x' ]

    steps:
    - uses: actions/checkout@v4

    - name: Setup .NET
      uses: actions/setup-dotnet@v4
      with:
        dotnet-version: ${{ matrix.dotnet-version }}

    - name: Restore dependencies
      run: dotnet restore

    - name: Build
      run: dotnet build --no-restore --configuration Release

    - name: Run tests
      run: dotnet test --no-build --verbosity normal --configuration Release --collect:"XPlat Code Coverage"

    - name: Upload coverage reports
      uses: codecov/codecov-action@v4
      with:
        file: ./coverage/**/coverage.cobertura.xml
        flags: unittests
        name: codecov-umbrella
```

#### Quality Gates
- **Unit Tests**: Must pass 100%
- **Coverage**: Minimum 80% overall coverage
- **Integration Tests**: Must pass in CI environment
- **Build**: Must compile successfully

## 9. Test Data Management

### Embedded Resource Testing Strategy

#### Test Data Loading Helper
```csharp
public static class TestDataHelper
{
    public static string LoadEmbeddedJson(string resourceName)
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream($"GmtTestTool.Tests.TestData.{resourceName}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public static ChipModel LoadTestChip(string chipName)
    {
        var json = LoadEmbeddedJson($"ChipDefinitions.{chipName}.json");
        return JsonConvert.DeserializeObject<ChipModel>(json);
    }
}
```

### Mock Data Scenarios

#### Success Scenarios
- Valid chip definitions with complete register/field hierarchies
- Successful hardware communication with expected responses
- Normal UI workflows and data binding

#### Error Scenarios
- Invalid JSON structures (missing required fields, type mismatches)
- Hardware communication failures (timeouts, connection errors)
- Boundary conditions (maximum/minimum register values)

#### Edge Cases
- Empty or null collections
- Unicode characters in chip names/descriptions
- Extremely large register counts
- Concurrent operations on shared resources

## 10. Test Metrics & Reporting

### Coverage Targets
- **Overall Coverage**: 80% line coverage, 75% branch coverage
- **Services**: 85% line coverage
- **ViewModels**: 80% line coverage
- **Models**: 90% line coverage
- **Utilities**: 95% line coverage

### Success Criteria
- ✅ All tests pass on local development machines
- ✅ No test failures in CI/CD pipeline
- ✅ Coverage reports generated and tracked over time
- ✅ New features include corresponding test coverage
- ✅ Test execution completes within 5 minutes

### Reporting Strategy
- **Local Development**: Visual Studio Test Explorer integration
- **CI/CD**: GitHub Actions test results and coverage reports
- **Code Coverage**: Codecov integration for historical tracking
- **Quality Metrics**: Automated PR comments with coverage deltas

## 11. Test Maintenance & Evolution

### Test Maintenance Guidelines

#### Code Changes
- **Production Code Changes**: Update corresponding tests immediately
- **Refactoring**: Use tests to validate refactoring maintains behavior
- **API Changes**: Update test mocks and assertions accordingly

#### Data Synchronization
- **Chip Definitions**: Keep test data synchronized with production chip files
- **Mock Behaviors**: Update mocks when hardware behavior changes
- **Test Expectations**: Validate expected results match current implementation

#### Test Code Quality
- **DRY Principle**: Extract common test setup into base classes
- **Naming Conventions**: Use descriptive test method names
- **Documentation**: Comment complex test scenarios

### Future Test Enhancements

#### Phase 2 (3-6 months)
- **UI Automation Testing**: WinAppDriver for critical UI workflows
- **Performance Testing**: Benchmark hardware communication speeds
- **Load Testing**: Multiple concurrent register operations

#### Phase 3 (6-12 months)
- **Hardware-in-the-Loop**: Integration tests with real devices
- **Cross-Platform**: Test on different Windows versions
- **Accessibility Testing**: UI accessibility compliance

## 12. Risks & Mitigations

### High Risk: Hardware Dependencies
**Risk**: Heavy reliance on physical USB devices makes testing difficult
**Mitigation**:
- Comprehensive mocking with `MockHardwareService`
- Clear separation between hardware abstraction and business logic
- Integration tests can be conditionally skipped when hardware unavailable

### Medium Risk: Complex State Management
**Risk**: Complex interdependencies between register fields and chip models
**Mitigation**:
- Focus unit tests on individual components with controlled inputs
- Use builder patterns for complex test object creation
- Test state transitions incrementally

### Medium Risk: Async Operation Testing
**Risk**: Extensive async/await patterns complicate test timing
**Mitigation**:
- Use `Task.CompletedTask` for synchronous test scenarios
- Implement controlled delays for timing-dependent tests
- Leverage `FluentAssertions` async assertion helpers

### Low Risk: UI Threading Concerns
**Risk**: WPF Dispatcher operations require special handling
**Mitigation**:
- Isolate ViewModel logic from UI threading concerns
- Test ViewModels independently of WPF controls
- Use dependency injection to mock UI dependencies

## 13. Roles & Responsibilities

### Development Team
- **Test Creation**: Write unit and integration tests for new features
- **Test Maintenance**: Update tests when refactoring production code
- **Test Execution**: Run tests locally during development

### QA Team (If Available)
- **Test Review**: Review test coverage and effectiveness
- **Integration Testing**: Execute manual/hardware integration tests
- **Regression Testing**: Validate releases against manual test suites

### CI/CD System
- **Automated Execution**: Run test suite on every PR and merge
- **Coverage Reporting**: Generate and track coverage metrics
- **Quality Gates**: Block releases with failing tests or low coverage

## 14. Success Metrics & KPIs

### Quantitative Metrics
- **Test Coverage**: Maintain 80%+ overall code coverage
- **Test Execution Time**: Keep test suite under 5 minutes
- **Test Pass Rate**: Achieve 100% pass rate in CI/CD
- **Defect Detection**: Reduce production bugs by 50% through testing

### Qualitative Metrics
- **Developer Confidence**: Faster feature development with test safety nets
- **Maintenance Efficiency**: Reduced debugging time for regressions
- **Code Quality**: Improved code design through testable architecture
- **Release Stability**: Fewer production issues and rollbacks

## 15. Timeline & Milestones

### Phase 1: Infrastructure (Week 1-2)
- [ ] Test project setup and configuration
- [ ] Basic test framework and utilities
- [ ] Initial test data organization

### Phase 2: Core Implementation (Week 3-8)
- [ ] Unit tests for all services (85% coverage target)
- [ ] Unit tests for ViewModels (80% coverage target)
- [ ] Unit tests for models and utilities (90% coverage target)

### Phase 3: Integration & Polish (Week 9-10)
- [ ] Integration test implementation
- [ ] Edge case and error scenario testing
- [ ] CI/CD pipeline integration

### Phase 4: Monitoring & Optimization (Week 11-12)
- [ ] Coverage analysis and optimization
- [ ] Performance testing and monitoring
- [ ] Documentation and training

## 16. References

### Project Documentation
- `README.md`: Project overview and setup instructions
- `AGENTS.md`: Development guidelines and coding standards
- `docs/REGISTER_SYSTEM_DEVELOPER_GUIDE_ZH.md`: Register system architecture
- `docs/WPF_DI_DataContext綁定機制.md`: Dependency injection setup

### Testing Resources
- [xUnit Documentation](https://xunit.net/docs/)
- [Moq Quickstart](https://github.com/moq/moq/wiki/Quickstart)
- [FluentAssertions](https://fluentassertions.com/introduction)
- [Testing WPF Applications](https://docs.microsoft.com/en-us/dotnet/desktop/wpf/testing/)

---

## Approval & Sign-off

**Test Plan Author**: Development Team
**Review Date**: 2026-01-15
**Approval Status**: Ready for Implementation

**Next Steps**:
1. Create test project structure
2. Implement infrastructure and base classes
3. Begin unit test implementation following the phased approach
4. Set up CI/CD integration for automated testing</content>
<parameter name="filePath">D:\github\Motor_Test_APP\GmtTestToolWrokspace\GmtTestToolV1\TEST_PLAN.md