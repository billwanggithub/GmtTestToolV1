import pytest
from playwright.sync_api import Page, sync_playwright
import pytest_html

@pytest.fixture(scope="module")
def webview_page():
    """
    Fixture to connect to the running app once for all tests.
    """
    with sync_playwright() as p:
        try:
            # Connect to the embedded WebView2 on port 9222
            browser = p.chromium.connect_over_cdp("http://localhost:9222")
            context = browser.contexts[0]
            page = context.pages[0]
            yield page
            # Optional: browser.close() - usually we don't want to close the app itself
        except Exception as e:
            pytest.fail(f"Could not connect to app: {e}")

def test_title(webview_page: Page):
    """Verify the page title is correct."""
    # The title in the HTML is "M8322CA 晶片配置介面"
    assert "M8322CA" in webview_page.title()
    print("Checked Title")

def test_switch_to_cco_mode(webview_page: Page):
    """Test switching to CCO mode."""
    # 0=COO, 1=CCO, 2=OOO, 3=COP
    webview_page.select_option("#configMode", value="1")
    
    # Assert that the CCO profile container has the 'active' class
    assert "active" in webview_page.eval_on_selector("#profile-cco", "el => el.className")
    print("Switched to CCO Mode")

def test_update_yp2_value(webview_page: Page):
    """Test updating a field in CCO mode."""
    # Ensure CCO mode is active
    webview_page.select_option("#configMode", value="1")
    
    # Wait for dropdown to be populated by C# data
    # We check if options count > 0
    webview_page.wait_for_function("document.getElementById('cco-yp2').options.length > 0")
    
    # Select index 1 (assuming there are at least 2 items)
    webview_page.select_option("#cco-yp2", index=1)
    
    # Verify the value is set
    val = webview_page.input_value("#cco-yp2")
    assert val != "", "YP2 value should not be empty"
    print(f"Updated YP2 value to: {val}")

def test_enable_cursor(webview_page: Page):
    """Test enabling the cursor checkbox."""
    # Force check the box
    webview_page.check("#cursorCheck")
    assert webview_page.is_checked("#cursorCheck") is True
    print("Cursor Enabled")

def test_screenshot_capture(webview_page: Page, extras):
    """Capture a screenshot to include in the report."""
    import base64
    
    # Capture screenshot as binary
    screenshot_bytes = webview_page.screenshot()
    
    # Encode to base64
    base64_img = base64.b64encode(screenshot_bytes).decode("utf-8")
    
    # Attach to the written HTML report via the 'extras' fixture
    # This renders an <img> tag in the report
    extras.append(pytest_html.extras.html(f'<div style="margin:10px"><img src="data:image/png;base64,{base64_img}" style="width:600px;border:1px solid #ccc;" /></div>'))
    
    print("Screenshot captured and attached to report")
