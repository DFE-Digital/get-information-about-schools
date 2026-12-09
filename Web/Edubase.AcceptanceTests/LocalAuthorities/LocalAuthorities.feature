Feature: LocalAuthorities

Scenario: View independent schools' next significant action dates link
Given I am logged in as a GIAS as BO and IEBT user
When I open the homepage in the browser
Then the "Tools" link is available
When I follow the "Tools" link
Then the page heading is "Tools"
When I scroll to the "Administration" heading
Then the "View independent schools' next significant action dates" link is available
When I follow the "View independent schools' next significant action dates" link
Then the page heading is "View independent schools' next significant action dates"
And the "Continue" button is available
And the "View predefined sets" link is available
And the "Cancel" link is available
