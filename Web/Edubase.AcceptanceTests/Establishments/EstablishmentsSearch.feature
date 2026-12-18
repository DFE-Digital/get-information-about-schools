Feature: Establishment search results by user type

# The scenarios have been designed to be user-centric so that multiple searches can be conducted
# for the same logged in user. This reduces the runtime of each scenario significantly when
# compared to a scenario where the signin dance is performed for every test case.

Scenario: Anonymous user can search for establishments by various criteria
    Given I am an anonymous user
    And the following establishment searches are defined:
        | Search By          | Search Value                   | Include Open Schools Only | Expected Matches |
        | Name               | The Starship Children's Centre | Yes                       |                1 |
        | Name               | The Starship Children's Centre | No                        |                1 |
        | URN                |                          20001 | Yes                       |                1 |
        | URN                |                          20001 | No                        |                1 |
        | Location           | CB23 8DY                       | Yes                       |                7 |
        | Location           | CB23 8DY                       | No                        |               15 |
        | Local Authority    | Barking and Dagenham           | Yes                       |              180 |
        | Local Authority    | Barking and Dagenham           | No                        |              265 |
        | All Establishments |                                | Yes                       |            30725 |
        | All Establishments |                                | No                        |            50574 |
    When I perform each search
    Then each search should return the expected number of establishments

Scenario: Back Office user can search for establishments by various criteria
    Given I am logged in as a back office user
    And the following establishment searches are defined:
        | Search By          | Search Value                   | Include Open Schools Only | Expected Matches |
        | Name               | The Starship Children's Centre | Yes                       |                1 |
        | Name               | The Starship Children's Centre | No                        |                1 |
        | URN                |                          20001 | Yes                       |                1 |
        | URN                |                          20001 | No                        |                1 |
        | Location           | CB23 8DY                       | Yes                       |                7 |
        | Location           | CB23 8DY                       | No                        |               31 |
        | Local Authority    | Barking and Dagenham           | Yes                       |              180 |
        | Local Authority    | Barking and Dagenham           | No                        |              417 |
        | All Establishments |                                | Yes                       |            30725 |
        | All Establishments |                                | No                        |            83171 |
    When I perform each search
    Then each search should return the expected number of establishments

Scenario: IEBT user can search for establishments by various criteria
    Given I am logged in as an IEBT user
    And the following establishment searches are defined:
        | Search By          | Search Value                   | Include Open Schools Only | Expected Matches |
        | Name               | The Starship Children's Centre | Yes                       |                1 |
        | Name               | The Starship Children's Centre | No                        |                1 |
        | URN                |                          20001 | Yes                       |                1 |
        | URN                |                          20001 | No                        |                1 |
        | Location           | CB23 8DY                       | Yes                       |                7 |
        | Location           | CB23 8DY                       | No                        |               15 |
        | Local Authority    | Barking and Dagenham           | Yes                       |              180 |
        | Local Authority    | Barking and Dagenham           | No                        |              278 |
        | All Establishments |                                | Yes                       |            30725 |
        | All Establishments |                                | No                        |            51010 |
    When I perform each search
    Then each search should return the expected number of establishments

Scenario: Academies Operations and Strategy user can search for establishments by various criteria
    Given I am logged in as an Academies Operations and Strategy user
    And the following establishment searches are defined:
        | Search By          | Search Value                   | Include Open Schools Only | Expected Matches |
        | Name               | The Starship Children's Centre | Yes                       |                1 |
        | Name               | The Starship Children's Centre | No                        |                1 |
        | URN                |                          20001 | Yes                       |                1 |
        | URN                |                          20001 | No                        |                1 |
        | Location           | CB23 8DY                       | Yes                       |                7 |
        | Location           | CB23 8DY                       | No                        |               15 |
        | Local Authority    | Barking and Dagenham           | Yes                       |              180 |
        | Local Authority    | Barking and Dagenham           | No                        |              342 |
        | All Establishments |                                | Yes                       |            30725 |
        | All Establishments |                                | No                        |            52154 |
    When I perform each search
    Then each search should return the expected number of establishments
