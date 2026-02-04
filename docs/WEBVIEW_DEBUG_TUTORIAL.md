# WebView2 Automation & Debugging Guide with Python

This guide details how to automate, debug, and generate test reports for the embedded WebView2 interface in the `GmtTestTool` application using Python and Playwright.

## 1. Prerequisites

Ensure you have Python installed (3.8+ recommended).

### Install Dependencies

Run the following command in your terminal to install the necessary libraries:

```bash
pip install playwright pytest pytest-playwright pytest-html
playwright install
```

* **playwright**: The core automation library.
* **pytest**: A robust testing framework.
* **pytest-html**: A plugin to generate HTML reports.

---

## 2. Application Configuration

To allow Playwright to control the embedded WebView, you must enable the **Remote Debugging Port**.

### Option A: Environment Variable (Recommended)

Set this variable before launching the `GmtTestTool`:

```powershell
# PowerShell
$env:WEBVIEW2_REMOTE_DEBUGGING_PORT = "9222"
dotnet run
```

### Option B: Code Modification

In `Views/Windows/WebBrowserWindow.xaml.cs`, uncomment or ensure this line is active for Debug builds:

```csharp
options.AdditionalBrowserArguments = "--remote-debugging-port=9222";
```

Once the app is running and the **Web View** window is open, it will listen on `localhost:9222`.

---

## 3. Basic Debugging Script

Create a script named `debug_webview.py` to test the connection and basic interactions.

```python
from playwright.sync_api import sync_playwright

def run():
    with sync_playwright() as p:
        # Connect to the running WebView2 instance via CDP (Chrome DevTools Protocol)
        try:
            browser = p.chromium.connect_over_cdp("http://localhost:9222")
        except Exception as e:
            print("❌ Could not connect! Is the app running with port 9222 enabled?")
            return

        # Usually the first context/page is your WebView
        context = browser.contexts[0]
        page = context.pages[0]
        
        print(f"✅ Connected to: {page.title()}")

        # Example Interaction: Select Config Mode 'CCO' (Value 1)
        # We wait for the element to be ready
        page.wait_for_selector("#configMode")
        page.select_option("#configMode", value="1")
        print("Updated Config Mode to CCO")

        # Example Interaction: Enable Cursor
        # Using check() is safer than click() for checkboxes
        page.check("#cursorCheck")
        print("Enabled Cursor")

        # Capture state
        page.screenshot(path="debug_screenshot.png")
        print("Snapshot saved to debug_screenshot.png")

if __name__ == "__main__":
    run()
```

### Key Debugging Tips

1. **Wait for Elements**: The WebView loads data asynchronously from C#. Always use `page.wait_for_selector(...)` or `page.wait_for_function(...)` (e.g., waiting for a dropdown to populate) before interacting.
2. **Visibility Matters**: If you switch tabs or profiles (e.g., from COO to CCO), elements from the previous profile (e.g., `#coo-yp2`) become hidden. Playwright will error if you try to click them. Always target the elements belonging to the **active** profile.

---

## 4. Automated Testing & Reporting with Pytest

For a professional workflow, use `pytest`. This allows you to organize tests, run assertions, and generate beautiful HTML reports automatically.

### Step 1: Create a Test File

Create a file named `tests_e2e/test_m8322_webview.py`:

```python
import pytest
from playwright.sync_api import Page, sync_playwright

@pytest.fixture(scope="module")
def webview_page():
    """
    Fixture to connect to the running app once for all tests.
    """
    with sync_playwright() as p:
        try:
            browser = p.chromium.connect_over_cdp("http://localhost:9222")
            context = browser.contexts[0]
            page = context.pages[0]
            yield page
        except Exception as e:
            pytest.fail(f"Could not connect to app: {e}")

def test_title(webview_page: Page):
    """Verify the page title is correct."""
    assert "M8322CA" in webview_page.title()

def test_switch_to_cco_mode(webview_page: Page):
    """Test switching to CCO mode."""
    webview_page.select_option("#configMode", value="1")
    
    # Assert that the CCO profile container is active
    assert "active" in webview_page.eval_on_selector("#profile-cco", "el => el.className")

def test_update_yp2_value(webview_page: Page):
    """Test updating a field in CCO mode."""
    # Ensure CCO mode is active from previous test or set it again
    webview_page.select_option("#configMode", value="1")
    
    # Wait for dropdown to be populated by C# data
    webview_page.wait_for_function("document.getElementById('cco-yp2').options.length > 0")
    
    # Select index 1
    webview_page.select_option("#cco-yp2", index=1)
    
    # Verify the value was set (you might need to know the specific value, e.g., '1')
    val = webview_page.input_value("#cco-yp2")
    assert val != "", "YP2 value should not be empty"

```python
import pytest
import pytest_html
from playwright.sync_api import Page, sync_playwright

# ... [fixture code remains the same] ...

# ... [other tests remain the same] ...

def test_screenshot_capture(webview_page: Page, extras):
    """Capture a screenshot and embed it into the HTML report."""
    import base64
    
    # 1. Capture screenshot as binary
    screenshot_bytes = webview_page.screenshot()
    
    # 2. Encode to base64
    base64_img = base64.b64encode(screenshot_bytes).decode("utf-8")
    
    # 3. Attach to the HTML report using the 'extras' fixture
    # This renders an interactive <img> tag in the report
    extras.append(pytest_html.extras.html(f'<div style="margin:10px"><img src="data:image/png;base64,{base64_img}" style="width:600px;border:1px solid #ccc;" /></div>'))
```

### Step 2: Run and Generate Report

Run the following command in your terminal:

```bash
pytest tests_e2e/test_m8322_webview.py --html=tests_e2e/report.html --self-contained-html
```

* **--html=report.html**: Generates the HTML file.
* **--self-contained-html**: Embeds CSS/JS into a single file for easy sharing.

### Step 3: View the Report

Open `report.html` in any browser. You will see:

* Pass/Fail status for each test function.
* Duration of each test.
* Detailed error logs (Traceback) if a test fails.

> **Note:** By default, **Passed** tests are collapsed. To view the captured screenshot:
>
> 1. Open `report.html`.
> 2. Ensure the "Passed" checkbox is selected in the summary header.
> 3. **Click on the row** for `test_screenshot_capture`.
> 4. You will see the image displayed under the **Extra** or log section.
