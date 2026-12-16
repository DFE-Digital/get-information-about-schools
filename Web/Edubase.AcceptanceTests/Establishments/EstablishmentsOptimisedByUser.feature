Feature: Establishments optimised by user

Scenario: Back Office user can search for Establishments by various criteria
Given I am logged in as a back office user
When I search for Establishments with the following criteria:
    | Search By          | Search Value                   | Include Open Schools Only |
    | name               | The Starship Children's Centre | Checked                   |
    | name               | The Starship Children's Centre | Unchecked                   |
    | URN                |                          20001 | Checked                   |
    | URN                |                          20001 | Unchecked                 |
    | location           | CB23 8DY                       | Checked                   |
    | location           | CB23 8DY                       | Unchecked                 |
    | local authority    | Barking and Dagenham           | Checked                   |
    | local authority    | Barking and Dagenham           | Unchecked                 |
    | all establishments |                                | Checked                   |
    | all establishments |                                | Unchecked                 |
Then I see the following number of matching Establishments for each criteria
    | Number Of Matches Expected |
    |                          1 |
    |                          1 |
    |                          1 |
    |                          1 |
    |                          7 |
    |                         31 |
    |                        180 |
    |                        417 |
    |                      30725 |
    |                      83171 |

Scenario: IEBT user can search for Establishments by various criteria
Given I am logged in as an IEBT user
When I search for Establishments with the following criteria:
    | Search By          | Search Value                   | Include Open Schools Only |
    | name               | The Starship Children's Centre | Checked                   |
    | name               | The Starship Children's Centre | Unchecked                   |
    | URN                |                          20001 | Checked                   |
    | URN                |                          20001 | Unchecked                 |
    | location           | CB23 8DY                       | Checked                   |
    | location           | CB23 8DY                       | Unchecked                 |
    | local authority    | Barking and Dagenham           | Checked                   |
    | local authority    | Barking and Dagenham           | Unchecked                 |
    | all establishments |                                | Checked                   |
    | all establishments |                                | Unchecked                 |
Then I see the following number of matching Establishments for each criteria
    | Number Of Matches Expected |
    |                          1 |
    |                          1 |
    |                          1 |
    |                          1 |
    |                          7 |
    |                         15 |
    |                        180 |
    |                        278 |
    |                      30725 |
    |                      51010 |

Scenario: Academies Operations and Strategy user can search for Establishments by various criteria
Given I am logged in as an Academies Operations and Strategy user
When I search for Establishments with the following criteria:
    | Search By          | Search Value                   | Include Open Schools Only |
    | name               | The Starship Children's Centre | Checked                   |
    | name               | The Starship Children's Centre | Unchecked                   |
    | URN                |                          20001 | Checked                   |
    | URN                |                          20001 | Unchecked                 |
    | location           | CB23 8DY                       | Checked                   |
    | location           | CB23 8DY                       | Unchecked                 |
    | local authority    | Barking and Dagenham           | Checked                   |
    | local authority    | Barking and Dagenham           | Unchecked                 |
    | all establishments |                                | Checked                   |
    | all establishments |                                | Unchecked                 |
Then I see the following number of matching Establishments for each criteria
    | Number Of Matches Expected |
    |                          1 |
    |                          1 |
    |                          1 |
    |                          1 |
    |                          7 |
    |                         15 |
    |                        180 |
    |                        342 |
    |                      30725 |
    |                      52154 |

Scenario: Anonymous user can search for Establishments by various criteria
Given I am an anonymous user
When I search for Establishments with the following criteria:
    | Search By          | Search Value                   | Include Open Schools Only |
    | name               | The Starship Children's Centre | Checked                   |
    | name               | The Starship Children's Centre | Unchecked                   |
    | URN                |                          20001 | Checked                   |
    | URN                |                          20001 | Unchecked                 |
    | location           | CB23 8DY                       | Checked                   |
    | location           | CB23 8DY                       | Unchecked                 |
    | local authority    | Barking and Dagenham           | Checked                   |
    | local authority    | Barking and Dagenham           | Unchecked                 |
    | all establishments |                                | Checked                   |
    | all establishments |                                | Unchecked                 |
Then I see the following number of matching Establishments for each criteria
    | Number Of Matches Expected |
    |                          1 |
    |                          1 |
    |                          1 |
    |                          1 |
    |                          7 |
    |                         15 |
    |                        180 |
    |                        265 |
    |                      30725 |
    |                      50574 |
