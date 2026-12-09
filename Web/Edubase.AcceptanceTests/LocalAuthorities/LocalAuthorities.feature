Feature: LocalAuthorities

Scenario Outline: View independent schools' next significant action dates link as a <Role> user
Given I am logged in to GIAS as a "<Role>" user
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

Examples:
    | Role |
    | BO   |
    | IEBT |
